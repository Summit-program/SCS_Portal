using System.Reflection;
using SCS_Portal.Data;
using SCS_Portal.Services.Notification;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.SharedServices
{
    public class NotificationService : INotificationService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;
        private readonly IEmployeeLookupService _employeeLookup;

        // controller name (== logic type name minus "NotiLogic") -> logic instance.
        private readonly IReadOnlyDictionary<string, INotiLogic> _logic;
        // resolved methods cached per "controller.action" so reflection lookup happens once per request.
        private readonly Dictionary<string, MethodInfo> _methodCache = new(StringComparer.OrdinalIgnoreCase);

        private const string LogicSuffix = "NotiLogic";

        public NotificationService(
            S1DigitalizeDBContext s1context,
            ApplicationDBContext tigercontext,
            IEmployeeLookupService employeeLookup,
            IEnumerable<INotiLogic> logic)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
            _employeeLookup = employeeLookup;
            _logic = logic.ToDictionary(
                l => l.GetType().Name.Replace(LogicSuffix, ""),
                StringComparer.OrdinalIgnoreCase);
        }

        // Data-driven dispatch: resolve MasNotification.notification_controller -> logic class and
        // notification_action -> method by reflection, then invoke int Action(ctx, computed).
        // Misconfiguration (typo'd controller/action) throws here so it surfaces immediately.
        private int Compute(string controller, string action, NotiContext ctx, IReadOnlyDictionary<string, int> computed)
        {
            if (!_logic.TryGetValue(controller, out var instance))
                throw new InvalidOperationException(
                    $"Notification: no logic class '{controller}{LogicSuffix}' for controller '{controller}'.");

            var cacheKey = controller + "." + action;
            if (!_methodCache.TryGetValue(cacheKey, out var method))
            {
                method = instance.GetType().GetMethod(action, BindingFlags.Public | BindingFlags.Instance)
                    ?? throw new InvalidOperationException(
                        $"Notification: no method '{action}' on {controller}{LogicSuffix}.");
                _methodCache[cacheKey] = method;
            }

            return (int)method.Invoke(instance, new object[] { ctx, computed })!;
        }

        // Loops the active MasNotification rows (data) and runs each row's logic (code).
        // Result is keyed by notification_code → the ViewData key the sidebar reads.
        public Dictionary<string, int> GetNotificationCounts(string? employeeId, HashSet<string> perms)
        {
            var ctx = new NotiContext(employeeId, perms, _s1context, _tigercontext, _employeeLookup);
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            // Active definitions, ordered so aggregates (higher order) run after their inputs.
            var defs = _s1context.MasNotification
                .Where(n => n.notification_is_active)
                .OrderBy(n => n.notification_order)
                .Select(n => new { n.notification_code, n.notification_controller, n.notification_action, n.permission_code })
                .ToList();

            foreach (var def in defs)
            {
                // Data-driven any-of gate: permission_code is a newline-separated list; the row shows
                // if the user holds ANY of them (empty = ungated). Single-perm rows split to one entry.
                if (!string.IsNullOrWhiteSpace(def.permission_code))
                {
                    var anyOf = def.permission_code.Split(new[] { '\n', '\r' },
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (anyOf.Length > 0 && !anyOf.Any(perms.Contains))
                        continue;
                }

                result[def.notification_code] = Compute(def.notification_controller, def.notification_action, ctx, result);
            }

            return result;
        }

        // Global counts for email dispatch: system context (no user), no permission gate.
        // Team-filtered / personal logic naturally yields 0 here and gets skipped downstream.
        private Dictionary<string, int> GetGlobalCounts()
        {
            var ctx = new NotiContext(null, new HashSet<string>(), _s1context, _tigercontext, _employeeLookup, isSystem: true);
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            var defs = _s1context.MasNotification
                .Where(n => n.notification_is_active)
                .OrderBy(n => n.notification_order)
                .Select(n => new { n.notification_code, n.notification_controller, n.notification_action })
                .ToList();

            foreach (var def in defs)
                result[def.notification_code] = Compute(def.notification_controller, def.notification_action, ctx, result);

            return result;
        }

        public List<NotificationEmailDto> BuildResponsibleEmails()
        {
            var counts = GetGlobalCounts();

            // notification_code -> display name (active only)
            var names = _s1context.MasNotification
                .Where(n => n.notification_is_active)
                .ToDictionary(n => n.notification_code, n => n.notification_name, StringComparer.OrdinalIgnoreCase);

            // active responsibles, but only for notifications that actually have pending items (count > 0)
            var pending = _s1context.MasNotificationResponsible
                .Where(r => r.notification_responsible_is_active)
                .Select(r => new { r.notification_code, r.personID })
                .ToList()
                .Where(r => counts.GetValueOrDefault(r.notification_code) > 0)
                .ToList();

            if (pending.Count == 0) return new();

            // resolve name + email from Tiger.
            // Key off PNT_Person.PersonID (decimal) — PNT_PersonDetail.PersonID is varchar in DB.
            var personIds = pending.Select(r => r.personID).Distinct().ToList();
            var infoByPerson = (from p in _tigercontext.PNT_Person
                                join d in _tigercontext.PNT_PersonDetail on p.PersonID equals d.PersonID
                                where personIds.Contains(p.PersonID) && d.Email != null && d.Email != ""
                                select new { p.PersonID, p.FnameE, p.LnameE, d.Email })
                               .ToList()
                               .GroupBy(x => x.PersonID)
                               .ToDictionary(g => g.Key, g => g.First());

            var result = new List<NotificationEmailDto>();

            // one email per person, aggregating all their pending notifications
            foreach (var grp in pending.GroupBy(r => r.personID))
            {
                if (!infoByPerson.TryGetValue(grp.Key, out var info)) continue; // no email on file → skip

                var items = grp
                    .Select(r => r.notification_code)
                    .Distinct()
                    .Select(code => new { name = names.GetValueOrDefault(code) ?? code, count = counts.GetValueOrDefault(code) })
                    .OrderByDescending(x => x.count)
                    .ToList();

                var fullName = $"{info.FnameE} {info.LnameE}".Trim();
                var total = items.Sum(x => x.count);
                var lines = string.Join("", items.Select(x => $"<li><b>{x.count}</b> — {x.name}</li>"));

                result.Add(new NotificationEmailDto
                {
                    Email = info.Email!,
                    Name = fullName,
                    Subject = $"You have {total} pending item(s) — S1-Digitalize",
                    Body = $"You have <b>{total}</b> pending item(s) waiting for your action:"
                         + $"<ul>{lines}</ul>"
                         + "Please log in to S1-Digitalize to review.",
                    Notifications = items.Select(x => x.name).ToList()
                });
            }

            return result;
        }
    }
}

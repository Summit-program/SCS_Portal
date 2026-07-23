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

        public List<NotificationEmailDto> BuildResponsibleEmails(string baseUrl)
        {
            var portalUrl = string.IsNullOrWhiteSpace(baseUrl) ? "https://s1.scseira.com" : baseUrl.TrimEnd('/');
            var counts = GetGlobalCounts();

            // notification_code -> display name (active only)
            var names = _s1context.MasNotification
                .Where(n => n.notification_is_active)
                .ToDictionary(n => n.notification_code, n => n.notification_name, StringComparer.OrdinalIgnoreCase);

            // active per-person responsibles, but only for notifications that actually have pending items (count > 0)
            var pending = _s1context.MasNotificationResponsible
                .Where(r => r.notification_responsible_is_active)
                .Select(r => new { r.notification_code, r.personID })
                .ToList()
                .Where(r => counts.GetValueOrDefault(r.notification_code) > 0)
                .ToList();

            // by-department responsibles: expand each active row to the active employees in that
            // department, then merge into the same per-person list (deduped below).
            var deptRows = _s1context.MasNotificationResponsibleDept
                .Where(r => r.notification_responsible_is_active)
                .Select(r => new { r.notification_code, r.cmb2code })
                .ToList()
                .Where(r => counts.GetValueOrDefault(r.notification_code) > 0)
                .ToList();

            if (deptRows.Count > 0)
            {
                // cmb2code is the dept key; PNT_Person stores the numeric Cmb2ID, so map code -> id first.
                var codes = deptRows.Select(r => r.cmb2code).Distinct().ToList();
                var deptMap = _tigercontext.PNM_Dept
                    .Where(d => d.deptCode != null && codes.Contains(d.deptCode))
                    .Select(d => new { d.deptID, d.deptCode })
                    .ToList();
                var idToCode = deptMap.GroupBy(x => x.deptID).ToDictionary(g => g.Key, g => g.First().deptCode!);
                var deptIds  = deptMap.Select(x => x.deptID).Distinct().ToList();

                var personsByCode = _tigercontext.PNT_Person
                    .Where(p => p.ResignStatus == true && p.ChkDeletePerson == true && deptIds.Contains(p.deptID))
                    .Select(p => new { p.deptID, p.PersonID })
                    .ToList()
                    .Where(p => idToCode.ContainsKey(p.deptID))
                    .GroupBy(p => idToCode[p.deptID])
                    .ToDictionary(g => g.Key, g => g.Select(x => x.PersonID).ToList());

                foreach (var dr in deptRows)
                    if (personsByCode.TryGetValue(dr.cmb2code, out var pids))
                        foreach (var pid in pids)
                            pending.Add(new { notification_code = dr.notification_code, personID = pid });
            }

            // Unique per (notification_code, personID): a person assigned both directly and via a
            // department gets that notification once; their single email aggregates all their codes.
            pending = pending.Distinct().ToList();

            if (pending.Count == 0) return new();

            // resolve name + email from Tiger.
            // Key off PNT_Person.PersonID (decimal) — PNT_PersonDetail.PersonID is varchar in DB.
            var personIds = pending.Select(r => r.personID).Distinct().ToList();
            var infoByPerson = (from p in _tigercontext.PNT_Person
                                join d in _tigercontext.PNT_PersonDetail on p.PersonID equals d.PersonID
                                where personIds.Contains(p.PersonID) && d.Email != null && d.Email != ""
                                      && d.Email.ToLower().Contains("scseira")   // company addresses only — skip external/personal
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
                    .Select(code => (name: names.GetValueOrDefault(code) ?? code, count: counts.GetValueOrDefault(code)))
                    .OrderByDescending(x => x.count)
                    .ToList();

                var fullName = $"{info.FnameE} {info.LnameE}".Trim();
                var total = items.Sum(x => x.count);

                result.Add(new NotificationEmailDto
                {
                    Email = info.Email!,
                    Name = fullName,
                    Subject = $"คุณมี {total} รายการที่รอดำเนินการ — S1-Digitalize",
                    Body = BuildTaskEmailBody(portalUrl, items),
                    Notifications = items.Select(x => x.name).ToList(),
                    Items = items
                });
            }

            return result;
        }

        // Personal email list: for each active company employee, compute their OWN personal
        // notifications and, if any have pending items, build one email addressed to them.
        // "Personal" is data-driven — a notification is personal when a menu item in the "Personal"
        // module points at it (menu_item_notification == notification_code). Counts run in per-user
        // mode (isSystem: false) so owner-scoped handlers produce a real count instead of 0.
        public List<NotificationEmailDto> BuildPersonalEmails(string baseUrl)
        {
            var portalUrl = string.IsNullOrWhiteSpace(baseUrl) ? "https://s1.scseira.com" : baseUrl.TrimEnd('/');

            // notification_code(s) referenced by an item in the "Personal" module.
            var personalCodes = (from i in _s1context.MasMenuItem
                                 join m in _s1context.MasMenuModule on i.menu_module_id equals m.menu_module_id
                                 where m.menu_module_label == "Personal"
                                       && i.menu_item_notification != null && i.menu_item_notification != ""
                                 select i.menu_item_notification!)
                                .Distinct()
                                .ToList();

            if (personalCodes.Count == 0) return new();

            var defs = _s1context.MasNotification
                .Where(n => n.notification_is_active && personalCodes.Contains(n.notification_code))
                .OrderBy(n => n.notification_order)
                .Select(n => new { n.notification_code, n.notification_name, n.notification_controller, n.notification_action })
                .ToList();

            if (defs.Count == 0) return new();

            // Active company employees: PersonCode drives NotiContext; name/email build the message.
            // Same join/filter shape as BuildResponsibleEmails (scseira addresses only).
            var employees = (from p in _tigercontext.PNT_Person
                             join d in _tigercontext.PNT_PersonDetail on p.PersonID equals d.PersonID
                             where p.ResignStatus == true && p.ChkDeletePerson == true
                                   && p.PersonCode != null && p.PersonCode != ""
                                   && d.Email != null && d.Email != "" && d.Email.ToLower().Contains("scseira")
                             select new { p.PersonCode, p.FnameE, p.LnameE, d.Email })
                            .ToList();

            var result = new List<NotificationEmailDto>();

            foreach (var emp in employees)
            {
                var ctx = new NotiContext(emp.PersonCode, new HashSet<string>(), _s1context, _tigercontext, _employeeLookup, isSystem: false);
                var computed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                var items = new List<(string name, int count)>();
                foreach (var def in defs)
                {
                    var count = Compute(def.notification_controller, def.notification_action, ctx, computed);
                    computed[def.notification_code] = count;
                    if (count > 0) items.Add((def.notification_name, count));
                }

                if (items.Count == 0) continue;

                items = items.OrderByDescending(x => x.count).ToList();
                var total = items.Sum(x => x.count);
                var fullName = $"{emp.FnameE} {emp.LnameE}".Trim();

                result.Add(new NotificationEmailDto
                {
                    Email = emp.Email!,
                    Name = fullName,
                    Subject = $"คุณมี {total} รายการที่รอดำเนินการ — S1-Digitalize",
                    Body = BuildTaskEmailBody(portalUrl, items),
                    Notifications = items.Select(x => x.name).ToList(),
                    Items = items
                });
            }

            return result;
        }

        // Shared branded task-list body: a red total card + one blue-accent card per notification
        // (highest first) + a portal button. Used by both the responsible and personal digests.
        private static string BuildTaskEmailBody(string portalUrl, List<(string name, int count)> items)
        {
            var total = items.Sum(x => x.count);

            var rows = string.Join("", items.Select(x => $@"
                    <tr><td style=""padding:5px 0;"">
                      <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""border:1px solid #ececec;border-left:4px solid #0074a5;border-radius:8px;background:#ffffff;"">
                        <tr>
                          <td style=""padding:13px 16px;font-size:15px;font-weight:600;color:#222222;"">{x.name}</td>
                          <td align=""right"" style=""padding:13px 16px;white-space:nowrap;"">
                            <span style=""display:inline-block;min-width:24px;padding:5px 12px;background:#c0392b;color:#ffffff;border-radius:16px;font-size:15px;font-weight:700;text-align:center;"">{x.count}</span>
                          </td>
                        </tr>
                      </table>
                    </td></tr>"));

            return $@"
                    <p style=""font-size:15px;color:#555555;margin:0 0 18px;"">คุณมีรายการที่รอการดำเนินการ กรุณาตรวจสอบและดำเนินการตามรายละเอียดด้านล่าง</p>

                    <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""margin:0 0 22px;"">
                      <tr><td align=""center"" style=""background:#fff5f5;border:1px solid #f3c6c6;border-radius:14px;padding:24px 18px;"">
                        <div style=""font-size:46px;font-weight:800;color:#c0392b;line-height:1;"">{total}</div>
                        <div style=""font-size:14px;color:#a85454;margin-top:8px;letter-spacing:.3px;"">รายการที่รอการดำเนินการของคุณ</div>
                      </td></tr>
                    </table>

                    <table width=""100%"" cellpadding=""0"" cellspacing=""0"">{rows}</table>

                    <table width=""100%"" cellpadding=""0"" cellspacing=""0"">
                      <tr><td align=""center"" style=""padding:26px 0 6px;"">
                        <table cellpadding=""0"" cellspacing=""0""><tr>
                          <td style=""border-radius:8px;background:#0074a5;box-shadow:0 2px 6px rgba(0,116,165,.3);"">
                            <a href=""{portalUrl}"" style=""display:inline-block;padding:14px 36px;color:#ffffff;text-decoration:none;font-weight:700;font-size:15px;"">เข้าสู่ระบบเพื่อดำเนินการ &rarr;</a>
                          </td>
                        </tr></table>
                      </td></tr>
                    </table>

                    <p style=""font-size:13px;color:#999999;text-align:center;margin:16px 0 0;"">กรุณาเข้าสู่ระบบเพื่อดำเนินการโดยเร็ว · ขอบคุณค่ะ</p>";
        }
    }
}

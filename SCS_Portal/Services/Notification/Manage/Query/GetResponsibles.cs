using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.Notification.Manage
{
    public class NotificationResponsibleRowVM
    {
        public int notification_responsible_id { get; set; }
        public string notification_code { get; set; } = string.Empty;
        public string notification_name { get; set; } = string.Empty;
        public decimal personID { get; set; }
        public string person_code { get; set; } = string.Empty;
        public string person_name { get; set; } = string.Empty;
        public string email { get; set; } = string.Empty;
        public bool is_active { get; set; }
    }

    public partial class NotificationAdminService
    {
        public List<NotificationResponsibleRowVM> GetAllResponsibles()
        {
            // S1: responsibles + notification names
            var rows = _s1context.MasNotificationResponsible
                .OrderBy(r => r.notification_code)
                .Select(r => new
                {
                    r.notification_responsible_id,
                    r.notification_code,
                    r.personID,
                    r.notification_responsible_is_active
                })
                .ToList();

            if (rows.Count == 0) return new();

            var noteNames = _s1context.MasNotification
                .ToDictionary(n => n.notification_code, n => n.notification_name, StringComparer.OrdinalIgnoreCase);

            // Tiger: names + emails for the referenced people
            var ids = rows.Select(r => r.personID).Distinct().ToList();

            var people = _tigercontext.PNT_Person
                .Where(p => ids.Contains(p.PersonID))
                .Select(p => new { p.PersonID, p.PersonCode, p.FnameE, p.LnameE })
                .ToList()
                .ToDictionary(p => p.PersonID, p => p);

            // Key off PNT_Person.PersonID (decimal) — PNT_PersonDetail.PersonID is varchar in DB.
            var emailByPerson = (from p in _tigercontext.PNT_Person
                                 join d in _tigercontext.PNT_PersonDetail on p.PersonID equals d.PersonID
                                 where ids.Contains(p.PersonID) && d.Email != null && d.Email != ""
                                 select new { p.PersonID, d.Email })
                                .ToList()
                                .GroupBy(x => x.PersonID)
                                .ToDictionary(g => g.Key, g => g.First().Email!);

            return rows.Select(r =>
            {
                people.TryGetValue(r.personID, out var p);
                return new NotificationResponsibleRowVM
                {
                    notification_responsible_id = r.notification_responsible_id,
                    notification_code = r.notification_code,
                    notification_name = noteNames.GetValueOrDefault(r.notification_code) ?? r.notification_code,
                    personID = r.personID,
                    person_code = p?.PersonCode ?? "",
                    person_name = p != null ? $"{p.FnameE} {p.LnameE}".Trim() : "(unknown)",
                    email = emailByPerson.GetValueOrDefault(r.personID) ?? "",
                    is_active = r.notification_responsible_is_active
                };
            }).ToList();
        }

        public List<MasNotificationModel> GetNotificationOptions() =>
            _s1context.MasNotification
                .OrderBy(n => n.notification_name)
                .ToList();
    }
}

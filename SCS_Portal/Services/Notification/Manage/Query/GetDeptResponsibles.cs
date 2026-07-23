using SCS_Portal.Helpers;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Services.Notification.Manage
{
    public class NotificationDeptResponsibleRowVM
    {
        public int notification_responsible_dept_id { get; set; }
        public string notification_code { get; set; } = string.Empty;
        public string notification_name { get; set; } = string.Empty;
        public string cmb2code { get; set; } = string.Empty;     // full Tiger code "06IT" — the key
        public string dept_display { get; set; } = string.Empty; // stripped "IT"
        public int recipient_count { get; set; }                 // active employees in dept that have an email
        public bool is_active { get; set; }
    }

    public partial class NotificationAdminService
    {
        public List<NotificationDeptResponsibleRowVM> GetAllDeptResponsibles()
        {
            var rows = _s1context.MasNotificationResponsibleDept
                .OrderBy(r => r.notification_code)
                .Select(r => new
                {
                    r.notification_responsible_dept_id,
                    r.notification_code,
                    r.cmb2code,
                    r.notification_responsible_is_active
                })
                .ToList();

            if (rows.Count == 0) return new();

            var noteNames = _s1context.MasNotification
                .ToDictionary(n => n.notification_code, n => n.notification_name, StringComparer.OrdinalIgnoreCase);

            // Map the referenced dept codes to their Cmb2IDs (PNT_Person stores the numeric id).
            var codes = rows.Select(r => r.cmb2code).Distinct().ToList();
            var deptMap = _tigercontext.PNM_Dept
                .Where(d => d.deptCode != null && codes.Contains(d.deptCode))
                .Select(d => new { d.deptID, d.deptCode })
                .ToList();
            var idToCode = deptMap.GroupBy(x => x.deptID).ToDictionary(g => g.Key, g => g.First().deptCode!);
            var deptIds  = deptMap.Select(x => x.deptID).Distinct().ToList();

            // Recipient counts: active employees with a company email, grouped by dept code.
            // Mirrors the dispatch filter (BuildResponsibleEmails) so the count = who actually gets emailed.
            var countByCode = (from p in _tigercontext.PNT_Person
                               join d in _tigercontext.PNT_PersonDetail on p.PersonID equals d.PersonID
                               where p.ResignStatus == true && p.ChkDeletePerson == true
                                  && deptIds.Contains(p.deptID)
                                  && d.Email != null && d.Email != ""
                                  && d.Email.ToLower().Contains("scseira")
                               select new { p.deptID, p.PersonID })
                              .ToList()
                              .Where(x => idToCode.ContainsKey(x.deptID))
                              .GroupBy(x => idToCode[x.deptID])
                              .ToDictionary(g => g.Key, g => g.Select(x => x.PersonID).Distinct().Count());

            return rows.Select(r => new NotificationDeptResponsibleRowVM
            {
                notification_responsible_dept_id = r.notification_responsible_dept_id,
                notification_code = r.notification_code,
                notification_name = noteNames.GetValueOrDefault(r.notification_code) ?? r.notification_code,
                cmb2code = r.cmb2code,
                dept_display = DeptCodeHelper.Strip(r.cmb2code),
                recipient_count = countByCode.GetValueOrDefault(r.cmb2code),
                is_active = r.notification_responsible_is_active
            }).ToList();
        }

        public List<DeptOptionVM> GetDeptOptions() =>
            _tigercontext.PNM_Dept
                .Where(d => d.deptCode != null)
                .ToList()
                .Select(d => new DeptOptionVM
                {
                    Cmb2Code    = d.deptCode ?? string.Empty,
                    DeptDisplay = DeptCodeHelper.Strip(d.deptCode),
                    DeptName    = d.deptName ?? string.Empty
                })
                .OrderBy(d => d.DeptDisplay)
                .ToList();
    }
}

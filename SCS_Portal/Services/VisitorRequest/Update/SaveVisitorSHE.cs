using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.VisitorRequest;

namespace SCS_Portal.Services.VisitorRequest
{
    public class VisitorSheSaveRequest
    {
        public int visitor_request_id { get; set; }
        public bool? is_related { get; set; }
        public bool? is_used_to_work { get; set; }
        public string? work_type { get; set; }
        public string? work_type_other { get; set; }
        public bool chk_equipment_brought { get; set; }
        public bool chk_cert_height { get; set; }
        public bool chk_health_check { get; set; }
        public bool chk_cert_crane { get; set; }
    }

    public partial class VisitorRequestService
    {
        // Upsert the SHE checklist snapshot — one row per request.
        public async Task<(bool success, string message)> SaveSheAsync(VisitorSheSaveRequest req, string employeeCode)
        {
            try
            {
                var exists = await _s1context.TrnVisitorRequest.AnyAsync(r => r.visitor_request_id == req.visitor_request_id);
                if (!exists) return (false, "Request not found.");

                var name = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                var now = DateTimeHelper.NowUnspecified;

                var entry = await _s1context.TrnVisitorSHE
                    .FirstOrDefaultAsync(x => x.visitor_request_id == req.visitor_request_id);

                if (entry == null)
                {
                    entry = new TrnVisitorSHEModel
                    {
                        visitor_request_id = req.visitor_request_id,
                        created_by = name,
                        created_date = now
                    };
                    _s1context.TrnVisitorSHE.Add(entry);
                }
                else
                {
                    entry.modified_by = name;
                    entry.modified_date = now;
                }

                entry.visitor_she_is_related      = req.is_related;
                entry.visitor_she_is_used_to_work = req.is_used_to_work;
                entry.visitor_she_work_type       = string.IsNullOrWhiteSpace(req.work_type) ? null : req.work_type.Trim();
                entry.visitor_she_work_type_other = (req.work_type == "other" && !string.IsNullOrWhiteSpace(req.work_type_other))
                    ? req.work_type_other.Trim() : null;
                entry.visitor_she_chk_equipment_brought = req.chk_equipment_brought;
                entry.visitor_she_chk_cert_height       = req.chk_cert_height;
                entry.visitor_she_chk_health_check      = req.chk_health_check;
                entry.visitor_she_chk_cert_crane        = req.chk_cert_crane;

                await _s1context.SaveChangesAsync();
                return (true, "SHE checklist saved.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

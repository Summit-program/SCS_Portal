using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.VisitorRequest
{
    public class MaterialOutCheckItem
    {
        public int material_id { get; set; }
        public string? status { get; set; }   // match / mismatch
        public string? note { get; set; }
    }

    public partial class VisitorRequestService
    {
        // Per-item security OUT check. Only the items supplied (with a status) are updated.
        public async Task<(bool success, string message)> SetMaterialOutAsync(int id, List<MaterialOutCheckItem> items, string employeeCode)
        {
            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.");
                if (!entry.visitor_request_has_material_takeout)
                    return (false, "This request has no material to check.");

                var toCheck = (items ?? new())
                    .Where(i => !string.IsNullOrWhiteSpace(i.status))
                    .ToList();
                if (toCheck.Count == 0) return (false, "Select match or mismatch for at least one item.");

                foreach (var i in toCheck)
                {
                    var st = i.status!.Trim().ToLowerInvariant();
                    if (st != "match" && st != "mismatch")
                        return (false, "Out check must be 'match' or 'mismatch'.");
                    if (st == "mismatch" && string.IsNullOrWhiteSpace(i.note))
                        return (false, "A note is required for a mismatch.");
                }

                var ids = toCheck.Select(i => i.material_id).ToList();
                var rows = await _s1context.TrnVisitorMaterial
                    .Where(m => m.visitor_request_id == id && ids.Contains(m.visitor_material_id))
                    .ToListAsync();

                var name = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                var now = DateTimeHelper.NowUnspecified;

                foreach (var row in rows)
                {
                    var i = toCheck.First(x => x.material_id == row.visitor_material_id);
                    row.visitor_material_out_status            = i.status!.Trim().ToLowerInvariant();
                    row.visitor_material_out_note              = string.IsNullOrWhiteSpace(i.note) ? null : i.note!.Trim();
                    row.visitor_material_checked_out_datetime  = now;
                    row.modified_by   = name;
                    row.modified_date = now;
                }

                // Incoming-material checks gate job closure (§6.7), so re-evaluate after saving.
                RecomputeJobStatus(entry);
                await _s1context.SaveChangesAsync();
                return (true, "Material out check saved.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

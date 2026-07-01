using SCS_Portal.Constants;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        public async Task<(bool success, string message)> SetMaterialGateAsync(int id, string status, string? note, string employeeCode)
        {
            status = (status ?? "").Trim().ToLowerInvariant();
            if (status != "match" && status != "mismatch")
                return (false, "Gate check must be 'match' or 'mismatch'.");

            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.");
                if (!entry.visitor_request_has_material_takeout)
                    return (false, "This request has no material take-out to check.");
                if (status == "mismatch" && string.IsNullOrWhiteSpace(note))
                    return (false, "A note is required for a mismatch.");

                entry.visitor_request_material_gate_status = status;
                entry.visitor_request_material_gate_note   = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
                entry.modified_by   = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                entry.modified_date = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();
                return (true, "Material gate check saved.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

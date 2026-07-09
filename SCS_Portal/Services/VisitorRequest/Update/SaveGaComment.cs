using SCS_Portal.Constants;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        // GA Officer comment per job (UC-08 / BR-J1) — free text, does not affect job closure.
        public async Task<(bool success, string message)> SaveGaCommentAsync(int id, string? comment, string employeeCode)
        {
            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(id);
                if (entry == null) return (false, "Request not found.");

                entry.visitor_request_ga_comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
                entry.modified_by   = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                entry.modified_date = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();
                return (true, "Comment saved.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

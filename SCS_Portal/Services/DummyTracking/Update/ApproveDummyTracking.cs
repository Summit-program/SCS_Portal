using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService
    {
        public async Task<(bool success, string message)> ApproveAsync(int id, bool approved, bool result, string leaderEmployeeId)
        {
            try
            {
                var record = await _s1context.TrnDummyTracking
                    .FirstOrDefaultAsync(t => t.dummy_tracking_id == id);

                if (record == null)
                    return (false, "Record not found.");

                if (record.dummy_tracking_status != "pending")
                    return (false, "This record has already been processed.");

                var leaderName = await GetEmployeeNameAsync(leaderEmployeeId);

                record.dummy_tracking_status = approved ? "approved" : "rejected";
                record.dummy_tracking_result = approved ? result : false;
                record.dummy_tracking_approved_by = leaderEmployeeId;
                record.dummy_tracking_approved_on = DateTime.Now;
                record.modified_by = leaderName;
                record.modified_date = DateTime.Now;

                await _s1context.SaveChangesAsync();

                return (true, approved ? "Approved successfully." : "Rejected successfully.");
            }
            catch (Exception ex)
            {
                return (false, $"An error occurred: {ex.Message}");
            }
        }
    }
}

using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService
    {
        public async Task<(bool success, string message)> DeleteAsync(int id)
        {
            try
            {
                var record = await _s1context.TrnDummyTracking
                    .FirstOrDefaultAsync(t => t.dummy_tracking_id == id);

                if (record == null)
                    return (false, "Record not found.");

                if (record.dummy_tracking_status != "pending")
                    return (false, "Cannot delete a record that has already been approved or rejected.");

                // Remove the photos from disk so deleted records don't leave orphaned files behind.
                DeleteDummyImage(record.dummy_tracking_image1);
                DeleteDummyImage(record.dummy_tracking_image2);
                DeleteDummyImage(record.dummy_tracking_image3);
                DeleteDummyImage(record.dummy_tracking_image4);
                DeleteDummyImage(record.dummy_tracking_image5);
                DeleteDummyImage(record.dummy_tracking_image6);

                var reasons = _s1context.TrnDummyReason
                    .Where(r => r.dummy_tracking_id == id);
                _s1context.TrnDummyReason.RemoveRange(reasons);
                _s1context.TrnDummyTracking.Remove(record);

                await _s1context.SaveChangesAsync();
                return (true, "Record deleted successfully.");
            }
            catch (Exception ex)
            {
                return (false, $"An error occurred: {ex.Message}");
            }
        }
    }
}

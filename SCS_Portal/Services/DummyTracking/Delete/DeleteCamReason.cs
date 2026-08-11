using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService
    {
        public async Task<(bool success, string message)> DeleteCamReasonAsync(int reasonCamId, string employeeId)
        {
            var reason = await _s1context.MasMapReasonCam.FirstOrDefaultAsync(r => r.reason_cam_id == reasonCamId);
            if (reason == null)
                return (false, "NG reason not found.");

            var inUse = await _s1context.TrnDummyReason.AsNoTracking()
                .AnyAsync(r => r.reason_cam_id == reasonCamId);
            if (inUse)
            {
                if (!reason.reason_cam_isactive)
                    return (false, "This reason is already inactive. It cannot be deleted because saved records reference it.");

                reason.reason_cam_isactive = false;
                reason.modified_by = employeeId;
                reason.modified_date = DateTime.Now;
                await _s1context.SaveChangesAsync();
                return (true, "This reason is ticked on saved records, so it was deactivated instead of deleted.");
            }

            _s1context.MasMapReasonCam.Remove(reason);
            await _s1context.SaveChangesAsync();
            return (true, "NG reason deleted.");
        }
    }
}

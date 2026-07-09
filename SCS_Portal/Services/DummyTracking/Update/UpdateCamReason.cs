using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService
    {
        public async Task<(bool success, string message)> UpdateCamReasonAsync(int reasonCamId, string desc, bool isActive, string employeeId)
        {
            desc = (desc ?? "").Trim();
            if (string.IsNullOrEmpty(desc))
                return (false, "Reason description is required.");

            var reason = await _s1context.MasMapReasonCam.FirstOrDefaultAsync(r => r.reason_cam_id == reasonCamId);
            if (reason == null)
                return (false, "NG reason not found.");

            var duplicate = await _s1context.MasMapReasonCam.AsNoTracking()
                .AnyAsync(r => r.reason_cam_name == reason.reason_cam_name
                    && r.reason_cam_desc == desc
                    && r.reason_cam_id != reasonCamId);
            if (duplicate)
                return (false, $"Camera {reason.reason_cam_name} already has this reason.");

            reason.reason_cam_desc = desc;
            reason.reason_cam_isactive = isActive;
            reason.modified_by = employeeId;
            reason.modified_date = DateTime.Now;
            await _s1context.SaveChangesAsync();

            return (true, "NG reason updated.");
        }
    }
}

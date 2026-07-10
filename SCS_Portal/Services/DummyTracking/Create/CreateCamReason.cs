using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService
    {
        public async Task<(bool success, string message)> CreateCamReasonAsync(int cameraId, string desc, string employeeId)
        {
            desc = (desc ?? "").Trim();
            if (string.IsNullOrEmpty(desc))
                return (false, "Reason description is required.");

            var camera = await _s1context.MasDummyCamera.AsNoTracking()
                .FirstOrDefaultAsync(c => c.dummy_camera_id == cameraId);
            if (camera == null)
                return (false, "Camera not found.");

            var duplicate = await _s1context.MasMapReasonCam.AsNoTracking()
                .AnyAsync(r => r.reason_cam_name == camera.dummy_camera_name && r.reason_cam_desc == desc);
            if (duplicate)
                return (false, $"Camera {camera.dummy_camera_name} already has this reason.");

            var maxSort = await _s1context.MasMapReasonCam.AsNoTracking()
                .MaxAsync(r => (int?)r.reason_cam_sort_order) ?? 0;

            _s1context.MasMapReasonCam.Add(new MasMapReasonCamModel
            {
                reason_cam_name = camera.dummy_camera_name,
                reason_cam_desc = desc,
                reason_cam_sort_order = maxSort + 1,
                reason_cam_isactive = true,
                created_by = employeeId,
                created_date = DateTime.Now
            });
            await _s1context.SaveChangesAsync();

            return (true, "NG reason added.");
        }
    }
}

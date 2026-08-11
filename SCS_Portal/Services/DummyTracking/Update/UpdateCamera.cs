using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService
    {
        public async Task<(bool success, string message)> UpdateCameraAsync(int cameraId, string name, int? sortOrder, bool isActive, string employeeId)
        {
            name = (name ?? "").Trim();
            if (string.IsNullOrEmpty(name))
                return (false, "Camera name is required.");

            var camera = await _s1context.MasDummyCamera.FirstOrDefaultAsync(c => c.dummy_camera_id == cameraId);
            if (camera == null)
                return (false, "Camera not found.");

            var duplicate = await _s1context.MasDummyCamera.AsNoTracking()
                .AnyAsync(c => c.dummy_camera_name == name && c.dummy_camera_id != cameraId);
            if (duplicate)
                return (false, $"Camera \"{name}\" already exists.");

            var oldName = camera.dummy_camera_name;

            await using var tx = await _s1context.Database.BeginTransactionAsync();
            try
            {
                camera.dummy_camera_name = name;
                camera.dummy_camera_sort_order = sortOrder;
                camera.dummy_camera_isactive = isActive;
                camera.modified_by = employeeId;
                camera.modified_date = DateTime.Now;

                // NG reasons are linked to the camera by name — rename them together.
                if (name != oldName)
                {
                    var reasons = await _s1context.MasMapReasonCam
                        .Where(r => r.reason_cam_name == oldName)
                        .ToListAsync();
                    foreach (var r in reasons)
                    {
                        r.reason_cam_name = name;
                        r.modified_by = employeeId;
                        r.modified_date = DateTime.Now;
                    }
                }

                await _s1context.SaveChangesAsync();
                await tx.CommitAsync();

                return (true, "Camera updated.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return (false, $"Failed to update camera: {ex.Message}");
            }
        }
    }
}

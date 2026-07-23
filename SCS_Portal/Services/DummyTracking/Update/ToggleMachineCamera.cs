using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService
    {
        // has = true → machine has this camera (remove exclusion row)
        // has = false → machine doesn't have it (add exclusion row)
        public async Task<(bool success, string message)> ToggleMachineCameraAsync(int workCenterId, int cameraId, bool has, string employeeId)
        {
            var existing = await _s1context.MasDummyCameraExclude
                .FirstOrDefaultAsync(e => e.map_work_center_id == workCenterId && e.dummy_camera_id == cameraId);

            if (has)
            {
                if (existing != null)
                {
                    _s1context.MasDummyCameraExclude.Remove(existing);
                    await _s1context.SaveChangesAsync();
                }
                return (true, "Camera enabled for this machine.");
            }

            if (existing == null)
            {
                _s1context.MasDummyCameraExclude.Add(new MasDummyCameraExcludeModel
                {
                    map_work_center_id = workCenterId,
                    dummy_camera_id = cameraId,
                    created_by = employeeId,
                    created_date = DateTime.Now
                });
                await _s1context.SaveChangesAsync();
            }
            return (true, "Camera disabled for this machine.");
        }
    }
}

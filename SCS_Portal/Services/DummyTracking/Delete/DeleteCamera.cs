using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService
    {
        public async Task<(bool success, string message)> DeleteCameraAsync(int cameraId, string employeeId)
        {
            var camera = await _s1context.MasDummyCamera.FirstOrDefaultAsync(c => c.dummy_camera_id == cameraId);
            if (camera == null)
                return (false, "Camera not found.");

            var slotHasPhotos = camera.dummy_camera_image_slot switch
            {
                1 => await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image1 != null),
                2 => await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image2 != null),
                3 => await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image3 != null),
                4 => await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image4 != null),
                5 => await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image5 != null),
                6 => await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image6 != null),
                _ => false
            };

            var reasonIds = await _s1context.MasMapReasonCam.AsNoTracking()
                .Where(r => r.reason_cam_name == camera.dummy_camera_name)
                .Select(r => r.reason_cam_id)
                .ToListAsync();
            var reasonsInUse = reasonIds.Count > 0 && await _s1context.TrnDummyReason.AsNoTracking()
                .AnyAsync(r => reasonIds.Contains(r.reason_cam_id));

            if (slotHasPhotos || reasonsInUse)
            {
                if (!camera.dummy_camera_isactive)
                    return (false, "This camera is already inactive. It cannot be deleted because saved records reference its photos or NG reasons.");

                camera.dummy_camera_isactive = false;
                camera.modified_by = employeeId;
                camera.modified_date = DateTime.Now;
                await _s1context.SaveChangesAsync();
                return (true, "This camera is referenced by saved records, so it was deactivated instead of deleted.");
            }

            await using var tx = await _s1context.Database.BeginTransactionAsync();
            try
            {
                // Two saves: EF has no configured relationship between these tables, so a single
                // batch may delete the camera before its excludes and trip FK_MasDummyCameraExclude_Camera.
                var excludes = await _s1context.MasDummyCameraExclude
                    .Where(e => e.dummy_camera_id == cameraId)
                    .ToListAsync();
                _s1context.MasDummyCameraExclude.RemoveRange(excludes);

                var reasons = await _s1context.MasMapReasonCam
                    .Where(r => r.reason_cam_name == camera.dummy_camera_name)
                    .ToListAsync();
                _s1context.MasMapReasonCam.RemoveRange(reasons);
                await _s1context.SaveChangesAsync();

                _s1context.MasDummyCamera.Remove(camera);
                await _s1context.SaveChangesAsync();
                await tx.CommitAsync();

                return (true, "Camera deleted.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return (false, $"Failed to delete camera: {ex.Message}");
            }
        }
    }
}

using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.DummyTracking
{
    public class CameraReasonDto
    {
        public int reason_cam_id { get; set; }
        public string reason_cam_desc { get; set; } = string.Empty;
        public bool isactive { get; set; }
    }

    public class CameraDto
    {
        public int camera_id { get; set; }
        public string name { get; set; } = string.Empty;
        public int image_slot { get; set; }
        public bool isactive { get; set; }
        public List<CameraReasonDto> reasons { get; set; } = new();
        public List<int> excluded_work_center_ids { get; set; } = new();
    }

    public partial class DummyTrackingService
    {
        // Inactive cameras are included (with isactive=false) so pages can still label
        // photos saved in their slot before deactivation; callers filter for entry forms.
        public async Task<List<CameraDto>> GetCamerasAsync()
        {
            var cameras = await _s1context.MasDummyCamera.AsNoTracking()
                .OrderBy(c => c.dummy_camera_sort_order ?? c.dummy_camera_image_slot)
                .ToListAsync();

            // Inactive reasons are included (flagged) so old records that have them ticked can
            // still display and keep them; entry forms hide them for new records.
            var reasons = await _s1context.MasMapReasonCam.AsNoTracking()
                .OrderBy(r => r.reason_cam_sort_order)
                .ToListAsync();

            var excludes = await _s1context.MasDummyCameraExclude.AsNoTracking().ToListAsync();

            return cameras.Select(c => new CameraDto
            {
                camera_id = c.dummy_camera_id,
                name = c.dummy_camera_name,
                image_slot = c.dummy_camera_image_slot,
                isactive = c.dummy_camera_isactive,
                reasons = reasons
                    .Where(r => r.reason_cam_name == c.dummy_camera_name)
                    .Select(r => new CameraReasonDto
                    {
                        reason_cam_id = r.reason_cam_id,
                        reason_cam_desc = r.reason_cam_desc,
                        isactive = r.reason_cam_isactive
                    })
                    .ToList(),
                excluded_work_center_ids = excludes
                    .Where(e => e.dummy_camera_id == c.dummy_camera_id)
                    .Select(e => e.map_work_center_id)
                    .ToList()
            }).ToList();
        }
    }
}

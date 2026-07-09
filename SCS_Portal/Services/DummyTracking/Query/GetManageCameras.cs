using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.DummyTracking
{
    public class ManageCamReasonRow
    {
        public int reason_cam_id { get; set; }
        public string reason_cam_desc { get; set; } = string.Empty;
        public int? reason_cam_sort_order { get; set; }
        public bool reason_cam_isactive { get; set; }
        public bool in_use { get; set; } // ticked on a saved record → delete becomes deactivate
    }

    public class ManageCameraRow
    {
        public int camera_id { get; set; }
        public string name { get; set; } = string.Empty;
        public int image_slot { get; set; }
        public int? sort_order { get; set; }
        public bool isactive { get; set; }
        public bool photo_in_use { get; set; } // saved records already hold photos in this slot
        public List<ManageCamReasonRow> reasons { get; set; } = new();
    }

    public class ManageCameraPageModel
    {
        public List<ManageCameraRow> cameras { get; set; } = new();
        public List<MachineDto> machines { get; set; } = new();
        public List<CameraExcludeDto> excludes { get; set; } = new();
    }

    public class MachineDto
    {
        public int id { get; set; }
        public string name { get; set; } = string.Empty;
    }

    public class CameraExcludeDto
    {
        public int work_center_id { get; set; }
        public int camera_id { get; set; }
    }

    public partial class DummyTrackingService
    {
        public async Task<ManageCameraPageModel> GetManageCamerasAsync()
        {
            var cameras = await _s1context.MasDummyCamera.AsNoTracking()
                .OrderBy(c => c.dummy_camera_sort_order ?? c.dummy_camera_image_slot)
                .ToListAsync();

            var reasons = await _s1context.MasMapReasonCam.AsNoTracking()
                .OrderBy(r => r.reason_cam_sort_order)
                .ToListAsync();

            var usedReasonIds = (await _s1context.TrnDummyReason.AsNoTracking()
                .Select(r => r.reason_cam_id)
                .Distinct()
                .ToListAsync()).ToHashSet();

            var photoInSlot = new Dictionary<int, bool>
            {
                [1] = await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image1 != null),
                [2] = await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image2 != null),
                [3] = await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image3 != null),
                [4] = await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image4 != null),
                [5] = await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image5 != null),
                [6] = await _s1context.TrnDummyTracking.AsNoTracking().AnyAsync(t => t.dummy_tracking_image6 != null)
            };

            var machines = await _s1context.MasMapWorkCenter.AsNoTracking()
                .Where(m => m.map_work_center_dept == scrap_dept.FI && m.map_work_center_machine.StartsWith("SM"))
                .OrderBy(m => m.map_work_center_machine)
                .Select(m => new MachineDto { id = m.map_work_center_id, name = m.map_work_center_machine })
                .ToListAsync();

            var excludes = await _s1context.MasDummyCameraExclude.AsNoTracking()
                .Select(e => new CameraExcludeDto { work_center_id = e.map_work_center_id, camera_id = e.dummy_camera_id })
                .ToListAsync();

            return new ManageCameraPageModel
            {
                cameras = cameras.Select(c => new ManageCameraRow
                {
                    camera_id = c.dummy_camera_id,
                    name = c.dummy_camera_name,
                    image_slot = c.dummy_camera_image_slot,
                    sort_order = c.dummy_camera_sort_order,
                    isactive = c.dummy_camera_isactive,
                    photo_in_use = photoInSlot[c.dummy_camera_image_slot],
                    reasons = reasons
                        .Where(r => r.reason_cam_name == c.dummy_camera_name)
                        .Select(r => new ManageCamReasonRow
                        {
                            reason_cam_id = r.reason_cam_id,
                            reason_cam_desc = r.reason_cam_desc,
                            reason_cam_sort_order = r.reason_cam_sort_order,
                            reason_cam_isactive = r.reason_cam_isactive,
                            in_use = usedReasonIds.Contains(r.reason_cam_id)
                        })
                        .ToList()
                }).ToList(),
                machines = machines,
                excludes = excludes
            };
        }
    }
}

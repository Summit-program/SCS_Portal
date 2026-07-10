using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class CheckItemImageDto
    {
        public string? path { get; set; }
        public string? caption { get; set; }
    }

    public class CheckItemDto
    {
        public int check_item_id { get; set; }
        public int? check_item_no { get; set; }
        public string check_item_name { get; set; } = string.Empty;
        public string? check_item_standard { get; set; }
        public bool check_item_require_photo { get; set; }
        public string? check_item_frequency { get; set; }
        public List<CheckItemImageDto> images { get; set; } = new();
    }

    public partial class PMCheckSheetService
    {
        // A machine with its own check items (map_work_center_id = the machine) gets that full
        // checklist INSTEAD OF the department default — not combined with it. Confirmed against
        // the seeded data: e.g. FM machine 10/15 has its own complete 12-item list, distinct from
        // the 11-item FM default, not the default plus 12 extra items.
        public async Task<List<CheckItemDto>> GetCheckItemsAsync(string dept, int workCenterId)
        {
            if (!Enum.TryParse<scrap_dept>(dept, true, out var deptEnum))
                return new List<CheckItemDto>();

            var specific = await _s1context.MasCheckItem.AsNoTracking()
                .Where(i => i.check_item_dept == deptEnum && i.check_item_isactive && i.map_work_center_id == workCenterId)
                .ToListAsync();

            var items = specific.Count > 0
                ? specific
                : await _s1context.MasCheckItem.AsNoTracking()
                    .Where(i => i.check_item_dept == deptEnum && i.check_item_isactive && i.map_work_center_id == null)
                    .ToListAsync();

            var itemIds = items.Select(i => i.check_item_id).ToList();
            var images = await _s1context.MasCheckItemImage.AsNoTracking()
                .Where(img => itemIds.Contains(img.check_item_id))
                .OrderBy(img => img.check_item_image_sort_order)
                .ToListAsync();

            return items
                .OrderBy(i => i.check_item_sort_order ?? i.check_item_no ?? int.MaxValue)
                .Select(i => new CheckItemDto
                {
                    check_item_id = i.check_item_id,
                    check_item_no = i.check_item_no,
                    check_item_name = i.check_item_name,
                    check_item_standard = i.check_item_standard,
                    check_item_require_photo = i.check_item_require_photo,
                    check_item_frequency = i.check_item_frequency,
                    images = images
                        .Where(img => img.check_item_id == i.check_item_id)
                        .Select(img => new CheckItemImageDto { path = img.check_item_image_path, caption = img.check_item_image_caption })
                        .ToList()
                })
                .ToList();
        }
    }
}

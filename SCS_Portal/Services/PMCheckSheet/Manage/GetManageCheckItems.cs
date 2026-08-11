using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class ManageCheckItemImageDto
    {
        public int image_id { get; set; }
        public string? path { get; set; }
        public string? caption { get; set; }
    }

    public class ManageCheckItemRow
    {
        public int check_item_id { get; set; }
        public string dept { get; set; } = string.Empty;
        public int? map_work_center_id { get; set; }
        public string machine_name { get; set; } = string.Empty; // "Default" when map_work_center_id is null
        public int? check_item_no { get; set; }
        public string check_item_name { get; set; } = string.Empty;
        public string? check_item_standard { get; set; }
        public bool check_item_require_photo { get; set; }
        public string? check_item_frequency { get; set; }
        public int? check_item_sort_order { get; set; }
        public bool check_item_isactive { get; set; }
        public bool in_use { get; set; } // referenced by a submitted check sheet → delete becomes deactivate
        public List<ManageCheckItemImageDto> images { get; set; } = new();
    }

    public partial class PMCheckSheetService
    {
        public async Task<List<ManageCheckItemRow>> GetManageCheckItemsAsync()
        {
            var items = await _s1context.MasCheckItem.AsNoTracking().ToListAsync();

            var itemIds = items.Select(i => i.check_item_id).ToList();
            var images = await _s1context.MasCheckItemImage.AsNoTracking()
                .Where(img => itemIds.Contains(img.check_item_id))
                .OrderBy(img => img.check_item_image_sort_order)
                .ToListAsync();

            var usedItemIds = await _s1context.TrnCheckSheetDetail.AsNoTracking()
                .Select(d => d.check_item_id)
                .Distinct()
                .ToListAsync();
            var usedSet = usedItemIds.ToHashSet();

            var machineNames = await _s1context.MasMapWorkCenter.AsNoTracking()
                .ToDictionaryAsync(m => m.map_work_center_id, m => m.map_work_center_machine);

            return items
                .OrderBy(i => i.check_item_dept)
                .ThenBy(i => i.map_work_center_id.HasValue && machineNames.ContainsKey(i.map_work_center_id.Value)
                    ? machineNames[i.map_work_center_id.Value] : "") // department default first
                .ThenBy(i => i.check_item_sort_order ?? i.check_item_no ?? int.MaxValue)
                .Select(i => new ManageCheckItemRow
                {
                    check_item_id = i.check_item_id,
                    dept = i.check_item_dept.ToString(),
                    map_work_center_id = i.map_work_center_id,
                    machine_name = i.map_work_center_id.HasValue
                        ? (machineNames.TryGetValue(i.map_work_center_id.Value, out var name) ? name : $"#{i.map_work_center_id}")
                        : "Default",
                    check_item_no = i.check_item_no,
                    check_item_name = i.check_item_name,
                    check_item_standard = i.check_item_standard,
                    check_item_require_photo = i.check_item_require_photo,
                    check_item_frequency = i.check_item_frequency,
                    check_item_sort_order = i.check_item_sort_order,
                    check_item_isactive = i.check_item_isactive,
                    in_use = usedSet.Contains(i.check_item_id),
                    images = images
                        .Where(img => img.check_item_id == i.check_item_id)
                        .Select(img => new ManageCheckItemImageDto
                        {
                            image_id = img.check_item_image_id,
                            path = img.check_item_image_path,
                            caption = img.check_item_image_caption
                        })
                        .ToList()
                })
                .ToList();
        }
    }
}

using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class CheckSheetDetailItemDto
    {
        public int check_item_id { get; set; }
        public int? check_item_no { get; set; }
        public string check_item_name { get; set; } = string.Empty;
        public string? check_item_standard { get; set; }
        public bool check_item_require_photo { get; set; }
        public string? result { get; set; }
        public string? image { get; set; }
        public string? remark { get; set; }
        public List<string> reference_images { get; set; } = new();
    }

    public class CheckSheetDetailDto
    {
        public int check_sheet_id { get; set; }
        public DateTime check_sheet_datetime { get; set; }
        public int map_work_center_id { get; set; }
        public string dept { get; set; } = string.Empty;
        public string machine { get; set; } = string.Empty;
        public string inspector_name { get; set; } = string.Empty;
        public string status { get; set; } = string.Empty;
        public string? approved_by_name { get; set; }
        public DateTime? approved_on { get; set; }
        public string? remark { get; set; }
        public List<CheckSheetDetailItemDto> items { get; set; } = new();
    }

    public partial class PMCheckSheetService
    {
        public async Task<CheckSheetDetailDto?> GetCheckSheetDetailAsync(int checkSheetId)
        {
            var header = await _s1context.TrnCheckSheet.AsNoTracking()
                .FirstOrDefaultAsync(t => t.check_sheet_id == checkSheetId);
            if (header == null) return null;

            var workCenter = await _s1context.MasMapWorkCenter.AsNoTracking()
                .FirstOrDefaultAsync(m => m.map_work_center_id == header.map_work_center_id);

            var details = await _s1context.TrnCheckSheetDetail.AsNoTracking()
                .Where(d => d.check_sheet_id == checkSheetId)
                .ToListAsync();

            var itemIds = details.Select(d => d.check_item_id).ToList();
            var checkItems = await _s1context.MasCheckItem.AsNoTracking()
                .Where(i => itemIds.Contains(i.check_item_id))
                .ToDictionaryAsync(i => i.check_item_id);

            var images = await _s1context.MasCheckItemImage.AsNoTracking()
                .Where(img => itemIds.Contains(img.check_item_id))
                .OrderBy(img => img.check_item_image_sort_order)
                .ToListAsync();

            var personCodes = new[] { header.check_sheet_inspector_id, header.check_sheet_approved_by }
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct()
                .ToList();
            var nameMap = await _tigercontext.PNT_Person
                .Where(pn => pn.PersonCode != null && personCodes.Contains(pn.PersonCode))
                .Select(pn => new { PersonCode = pn.PersonCode!, Name = (pn.FnameE + " " + pn.LnameE).Trim() })
                .ToDictionaryAsync(pn => pn.PersonCode, pn => pn.Name);
            string ResolveName(string? code) =>
                !string.IsNullOrEmpty(code) && nameMap.TryGetValue(code, out var n) ? n : (code ?? "");

            var items = details
                .Select(d =>
                {
                    checkItems.TryGetValue(d.check_item_id, out var ci);
                    return new CheckSheetDetailItemDto
                    {
                        check_item_id = d.check_item_id,
                        check_item_no = ci?.check_item_no,
                        check_item_name = ci?.check_item_name ?? "",
                        check_item_standard = ci?.check_item_standard,
                        check_item_require_photo = ci?.check_item_require_photo ?? false,
                        result = d.check_sheet_detail_result,
                        image = d.check_sheet_detail_image,
                        remark = d.check_sheet_detail_remark,
                        reference_images = images
                            .Where(img => img.check_item_id == d.check_item_id)
                            .Select(img => img.check_item_image_path ?? "")
                            .Where(path => path != "")
                            .ToList()
                    };
                })
                // Same ordering rule as GetCheckItemsAsync, so edit/view shows the checklist
                // in the same order as the create page.
                .OrderBy(i => checkItems.TryGetValue(i.check_item_id, out var master)
                    ? master.check_item_sort_order ?? master.check_item_no ?? int.MaxValue
                    : int.MaxValue)
                .ToList();

            return new CheckSheetDetailDto
            {
                check_sheet_id = header.check_sheet_id,
                check_sheet_datetime = header.check_sheet_datetime,
                map_work_center_id = header.map_work_center_id,
                dept = workCenter?.map_work_center_dept.ToString() ?? "",
                machine = workCenter?.map_work_center_machine ?? "",
                inspector_name = ResolveName(header.check_sheet_inspector_id),
                status = header.check_sheet_status,
                approved_by_name = header.check_sheet_approved_by != null ? ResolveName(header.check_sheet_approved_by) : null,
                approved_on = header.check_sheet_approved_on,
                remark = header.check_sheet_remark,
                items = items
            };
        }
    }
}

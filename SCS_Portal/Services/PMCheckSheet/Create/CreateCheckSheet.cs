using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class CheckSheetDetailInput
    {
        public int check_item_id { get; set; }
        public string? result { get; set; }
        public string? remark { get; set; }
        public IFormFile? photo { get; set; }
    }

    public class CreateCheckSheetRequest
    {
        public int map_work_center_id { get; set; }
        public string? check_sheet_remark { get; set; }
        public List<CheckSheetDetailInput> items { get; set; } = new();
    }

    public partial class PMCheckSheetService
    {
        public async Task<(bool success, string message)> CreateCheckSheetAsync(CreateCheckSheetRequest request, string employeeId)
        {
            var workCenter = await _s1context.MasMapWorkCenter.AsNoTracking()
                .FirstOrDefaultAsync(m => m.map_work_center_id == request.map_work_center_id);
            if (workCenter == null) return (false, "ไม่พบเครื่องจักรที่เลือก");

            if (request.items.Count == 0) return (false, "กรุณาระบุผลตรวจอย่างน้อย 1 ข้อ");

            var itemIds = request.items.Select(i => i.check_item_id).ToList();
            var checkItems = await _s1context.MasCheckItem.AsNoTracking()
                .Where(i => itemIds.Contains(i.check_item_id))
                .ToDictionaryAsync(i => i.check_item_id);

            foreach (var input in request.items)
            {
                if (!checkItems.TryGetValue(input.check_item_id, out var checkItem))
                    return (false, $"ไม่พบหัวข้อตรวจสอบ ({input.check_item_id})");

                if (string.IsNullOrWhiteSpace(input.result))
                    return (false, $"กรุณาระบุผลตรวจของหัวข้อ \"{checkItem.check_item_name}\"");

                if (checkItem.check_item_require_photo && (input.photo == null || input.photo.Length == 0))
                    return (false, $"หัวข้อ \"{checkItem.check_item_name}\" ต้องถ่ายรูปประกอบ");
            }

            var employeeName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
            var now = DateTimeHelper.NowUnspecified;
            var dept = workCenter.map_work_center_dept.ToString();

            // Photos go to disk first (a bad image aborts before the DB is touched), then both
            // DB saves run in one transaction — a mid-save failure can no longer leave a
            // header-only "ghost" sheet in the Pending tab or orphaned photo files.
            var savedPhotos = new Dictionary<CheckSheetDetailInput, string>();
            try
            {
                foreach (var input in request.items)
                    if (input.photo != null && input.photo.Length > 0)
                        savedPhotos[input] = await SaveInspectionPhotoAsync(input.photo, dept, now);

                await using var tx = await _s1context.Database.BeginTransactionAsync();

                var checkSheet = new TrnCheckSheetModel
                {
                    map_work_center_id = request.map_work_center_id,
                    check_sheet_datetime = now,
                    check_sheet_inspector_id = employeeId,
                    check_sheet_status = "pending",
                    check_sheet_remark = string.IsNullOrWhiteSpace(request.check_sheet_remark) ? null : request.check_sheet_remark,
                    created_by = employeeName,
                    created_date = now
                };
                _s1context.TrnCheckSheet.Add(checkSheet);
                await _s1context.SaveChangesAsync();

                foreach (var input in request.items)
                {
                    _s1context.TrnCheckSheetDetail.Add(new TrnCheckSheetDetailModel
                    {
                        check_sheet_id = checkSheet.check_sheet_id,
                        check_item_id = input.check_item_id,
                        check_sheet_detail_result = input.result,
                        check_sheet_detail_image = savedPhotos.TryGetValue(input, out var imagePath) ? imagePath : null,
                        check_sheet_detail_remark = string.IsNullOrWhiteSpace(input.remark) ? null : input.remark,
                        created_by = employeeName,
                        created_date = now
                    });
                }

                await _s1context.SaveChangesAsync();
                await tx.CommitAsync();
                return (true, "บันทึก Check Sheet สำเร็จ");
            }
            catch (Exception ex)
            {
                foreach (var path in savedPhotos.Values)
                    DeleteInspectionPhoto(path);
                return (false, $"บันทึกไม่สำเร็จ กรุณาลองใหม่อีกครั้ง ({ex.Message})");
            }
        }
    }
}

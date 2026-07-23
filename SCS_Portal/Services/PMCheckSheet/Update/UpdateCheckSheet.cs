using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class UpdateCheckSheetRequest
    {
        public int check_sheet_id { get; set; }
        public string? check_sheet_remark { get; set; }
        public List<CheckSheetDetailInput> items { get; set; } = new();
    }

    public partial class PMCheckSheetService
    {
        public async Task<(bool success, string message)> UpdateCheckSheetAsync(UpdateCheckSheetRequest request, string employeeId)
        {
            var checkSheet = await _s1context.TrnCheckSheet.FirstOrDefaultAsync(t => t.check_sheet_id == request.check_sheet_id);
            if (checkSheet == null) return (false, "ไม่พบข้อมูล");

            if (checkSheet.check_sheet_status != "pending")
                return (false, "รายการนี้ถูกตรวจไปแล้ว ไม่สามารถแก้ไขได้");

            var workCenter = await _s1context.MasMapWorkCenter.AsNoTracking()
                .FirstOrDefaultAsync(m => m.map_work_center_id == checkSheet.map_work_center_id);
            if (workCenter == null) return (false, "ไม่พบเครื่องจักรของรายการนี้");

            var details = await _s1context.TrnCheckSheetDetail
                .Where(d => d.check_sheet_id == request.check_sheet_id)
                .ToDictionaryAsync(d => d.check_item_id);

            var itemIds = request.items.Select(i => i.check_item_id).ToList();
            var checkItems = await _s1context.MasCheckItem.AsNoTracking()
                .Where(i => itemIds.Contains(i.check_item_id))
                .ToDictionaryAsync(i => i.check_item_id);

            foreach (var input in request.items)
            {
                if (!checkItems.TryGetValue(input.check_item_id, out var checkItem))
                    return (false, $"ไม่พบหัวข้อตรวจสอบ ({input.check_item_id})");

                if (!details.ContainsKey(input.check_item_id))
                    return (false, $"หัวข้อ \"{checkItem.check_item_name}\" ไม่อยู่ใน Check Sheet นี้");

                if (string.IsNullOrWhiteSpace(input.result))
                    return (false, $"กรุณาระบุผลตรวจของหัวข้อ \"{checkItem.check_item_name}\"");

                // A photo-required item is satisfied by either the photo already on file or a retake.
                var hasExistingPhoto = !string.IsNullOrEmpty(details[input.check_item_id].check_sheet_detail_image);
                if (checkItem.check_item_require_photo && !hasExistingPhoto && (input.photo == null || input.photo.Length == 0))
                    return (false, $"หัวข้อ \"{checkItem.check_item_name}\" ต้องถ่ายรูปประกอบ");
            }

            var employeeName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
            var now = DateTimeHelper.NowUnspecified;
            var dept = workCenter.map_work_center_dept.ToString();

            // Replaced photos are deleted only AFTER the DB save succeeds — if anything fails,
            // the new files are removed instead and the record keeps pointing at the old photo.
            var newPhotos = new List<string>();
            var replacedPhotos = new List<string?>();
            try
            {
                foreach (var input in request.items)
                {
                    var detail = details[input.check_item_id];
                    detail.check_sheet_detail_result = input.result;
                    detail.check_sheet_detail_remark = string.IsNullOrWhiteSpace(input.remark) ? null : input.remark;

                    if (input.photo != null && input.photo.Length > 0)
                    {
                        // Keep the original sheet date so the new file lands in the same yyyyMMdd folder.
                        var newPath = await SaveInspectionPhotoAsync(input.photo, dept, checkSheet.check_sheet_datetime);
                        newPhotos.Add(newPath);
                        replacedPhotos.Add(detail.check_sheet_detail_image);
                        detail.check_sheet_detail_image = newPath;
                    }

                    detail.modified_by = employeeName;
                    detail.modified_date = now;
                }

                checkSheet.check_sheet_remark = string.IsNullOrWhiteSpace(request.check_sheet_remark) ? null : request.check_sheet_remark;
                checkSheet.modified_by = employeeName;
                checkSheet.modified_date = now;

                await _s1context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                foreach (var path in newPhotos)
                    DeleteInspectionPhoto(path);
                return (false, $"แก้ไขไม่สำเร็จ กรุณาลองใหม่อีกครั้ง ({ex.Message})");
            }

            foreach (var path in replacedPhotos)
                DeleteInspectionPhoto(path);
            return (true, "แก้ไข Check Sheet สำเร็จ");
        }
    }
}

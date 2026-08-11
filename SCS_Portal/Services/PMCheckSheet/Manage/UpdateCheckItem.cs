using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class UpdateCheckItemRequest
    {
        public int check_item_id { get; set; }
        public string dept { get; set; } = string.Empty;
        public int? map_work_center_id { get; set; }
        public int? check_item_no { get; set; }
        public string check_item_name { get; set; } = string.Empty;
        public string? check_item_standard { get; set; }
        public bool check_item_require_photo { get; set; }
        public string? check_item_frequency { get; set; }
        public int? check_item_sort_order { get; set; }
        public bool check_item_isactive { get; set; } = true;
        public List<int>? keep_image_ids { get; set; }
        public List<string>? keep_image_captions { get; set; }
        public List<IFormFile>? new_images { get; set; }
        public List<string>? new_image_captions { get; set; }
    }

    public partial class PMCheckSheetService
    {
        public async Task<(bool success, string message)> UpdateCheckItemAsync(UpdateCheckItemRequest request, string employeeId)
        {
            if (!Enum.TryParse<scrap_dept>(request.dept, true, out var deptEnum))
                return (false, "Invalid department.");
            if (string.IsNullOrWhiteSpace(request.check_item_name))
                return (false, "Item name is required.");

            var item = await _s1context.MasCheckItem.FirstOrDefaultAsync(i => i.check_item_id == request.check_item_id);
            if (item == null)
                return (false, "Check item not found.");

            var existingImages = await _s1context.MasCheckItemImage
                .Where(img => img.check_item_id == item.check_item_id)
                .ToListAsync();

            var keepIds = (request.keep_image_ids ?? new List<int>()).ToHashSet();
            var removedImages = existingImages.Where(img => !keepIds.Contains(img.check_item_image_id)).ToList();

            // Save new photos first; replaced files are deleted only after the DB commit.
            var savedPaths = new List<string>();
            try
            {
                foreach (var file in request.new_images ?? new List<IFormFile>())
                    savedPaths.Add(await SaveExampleImageAsync(file, deptEnum.ToString()));
            }
            catch (Exception ex)
            {
                foreach (var p in savedPaths) DeleteInspectionPhoto(p);
                return (false, $"Failed to save example image: {ex.Message}");
            }

            await using var tx = await _s1context.Database.BeginTransactionAsync();
            try
            {
                item.check_item_dept = deptEnum;
                item.map_work_center_id = request.map_work_center_id;
                item.check_item_no = request.check_item_no;
                item.check_item_name = request.check_item_name.Trim();
                item.check_item_standard = string.IsNullOrWhiteSpace(request.check_item_standard) ? null : request.check_item_standard.Trim();
                item.check_item_require_photo = request.check_item_require_photo;
                item.check_item_frequency = string.IsNullOrWhiteSpace(request.check_item_frequency) ? null : request.check_item_frequency.Trim();
                item.check_item_sort_order = request.check_item_sort_order;
                item.check_item_isactive = request.check_item_isactive;
                item.modified_by = employeeId;
                item.modified_date = DateTime.Now;

                // Kept images: refresh caption and sort order to match the order shown in the modal.
                var keepList = request.keep_image_ids ?? new List<int>();
                for (int i = 0; i < keepList.Count; i++)
                {
                    var img = existingImages.FirstOrDefault(x => x.check_item_image_id == keepList[i]);
                    if (img == null) continue;
                    img.check_item_image_caption = request.keep_image_captions != null && i < request.keep_image_captions.Count
                        && !string.IsNullOrWhiteSpace(request.keep_image_captions[i])
                        ? request.keep_image_captions[i].Trim() : null;
                    img.check_item_image_sort_order = i + 1;
                    img.modified_by = employeeId;
                    img.modified_date = DateTime.Now;
                }

                for (int i = 0; i < savedPaths.Count; i++)
                {
                    _s1context.MasCheckItemImage.Add(new MasCheckItemImageModel
                    {
                        check_item_id = item.check_item_id,
                        check_item_image_path = savedPaths[i],
                        check_item_image_caption = request.new_image_captions != null && i < request.new_image_captions.Count
                            && !string.IsNullOrWhiteSpace(request.new_image_captions[i])
                            ? request.new_image_captions[i].Trim() : null,
                        check_item_image_sort_order = keepList.Count + i + 1,
                        created_by = employeeId,
                        created_date = DateTime.Now
                    });
                }

                _s1context.MasCheckItemImage.RemoveRange(removedImages);

                await _s1context.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                foreach (var p in savedPaths) DeleteInspectionPhoto(p);
                return (false, $"Failed to update check item: {ex.Message}");
            }

            foreach (var img in removedImages)
                DeleteInspectionPhoto(img.check_item_image_path);

            return (true, "Check item updated.");
        }
    }
}

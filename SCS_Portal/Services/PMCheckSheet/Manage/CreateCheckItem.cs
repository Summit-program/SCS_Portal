using SCS_Portal.Models.Enums;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class CreateCheckItemRequest
    {
        public string dept { get; set; } = string.Empty;
        public int? map_work_center_id { get; set; }
        public int? check_item_no { get; set; }
        public string check_item_name { get; set; } = string.Empty;
        public string? check_item_standard { get; set; }
        public bool check_item_require_photo { get; set; }
        public string? check_item_frequency { get; set; }
        public int? check_item_sort_order { get; set; }
        public bool check_item_isactive { get; set; } = true;
        public List<IFormFile>? new_images { get; set; }
        public List<string>? new_image_captions { get; set; }
    }

    public partial class PMCheckSheetService
    {
        public async Task<(bool success, string message)> CreateCheckItemAsync(CreateCheckItemRequest request, string employeeId)
        {
            if (!Enum.TryParse<scrap_dept>(request.dept, true, out var deptEnum))
                return (false, "Invalid department.");
            if (string.IsNullOrWhiteSpace(request.check_item_name))
                return (false, "Item name is required.");

            // Photos first: if an image fails to save we bail before touching the DB.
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
                var item = new MasCheckItemModel
                {
                    check_item_dept = deptEnum,
                    map_work_center_id = request.map_work_center_id,
                    check_item_no = request.check_item_no,
                    check_item_name = request.check_item_name.Trim(),
                    check_item_standard = string.IsNullOrWhiteSpace(request.check_item_standard) ? null : request.check_item_standard.Trim(),
                    check_item_require_photo = request.check_item_require_photo,
                    check_item_frequency = string.IsNullOrWhiteSpace(request.check_item_frequency) ? null : request.check_item_frequency.Trim(),
                    check_item_sort_order = request.check_item_sort_order,
                    check_item_isactive = request.check_item_isactive,
                    created_by = employeeId,
                    created_date = DateTime.Now
                };
                _s1context.MasCheckItem.Add(item);
                await _s1context.SaveChangesAsync();

                for (int i = 0; i < savedPaths.Count; i++)
                {
                    _s1context.MasCheckItemImage.Add(new MasCheckItemImageModel
                    {
                        check_item_id = item.check_item_id,
                        check_item_image_path = savedPaths[i],
                        check_item_image_caption = request.new_image_captions != null && i < request.new_image_captions.Count
                            && !string.IsNullOrWhiteSpace(request.new_image_captions[i])
                            ? request.new_image_captions[i].Trim() : null,
                        check_item_image_sort_order = i + 1,
                        created_by = employeeId,
                        created_date = DateTime.Now
                    });
                }
                await _s1context.SaveChangesAsync();
                await tx.CommitAsync();

                return (true, "Check item created.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                foreach (var p in savedPaths) DeleteInspectionPhoto(p);
                return (false, $"Failed to create check item: {ex.Message}");
            }
        }
    }
}

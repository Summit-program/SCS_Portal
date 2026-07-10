using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Services.PMCheckSheet
{
    public partial class PMCheckSheetService
    {
        // Copies a checklist (dept default when sourceWorkCenterId is null, or another machine's
        // list) onto a machine that has no items yet, duplicating example image files so the new
        // rows don't share files with the source (deleting one later must not break the other).
        public async Task<(bool success, string message)> CopyCheckItemsAsync(string dept, int? sourceWorkCenterId, int targetWorkCenterId, string employeeId)
        {
            if (!Enum.TryParse<scrap_dept>(dept, true, out var deptEnum))
                return (false, "Invalid department.");
            if (sourceWorkCenterId == targetWorkCenterId)
                return (false, "Source and target machine are the same.");

            var targetHasItems = await _s1context.MasCheckItem.AsNoTracking()
                .AnyAsync(i => i.check_item_dept == deptEnum && i.map_work_center_id == targetWorkCenterId);
            if (targetHasItems)
                return (false, "The target machine already has check items. Delete them first if you want to copy over.");

            var sourceItems = await _s1context.MasCheckItem.AsNoTracking()
                .Where(i => i.check_item_dept == deptEnum && i.map_work_center_id == sourceWorkCenterId && i.check_item_isactive)
                .ToListAsync();
            if (sourceItems.Count == 0)
                return (false, "The source has no active check items to copy.");

            var sourceItemIds = sourceItems.Select(i => i.check_item_id).ToList();
            var sourceImages = await _s1context.MasCheckItemImage.AsNoTracking()
                .Where(img => sourceItemIds.Contains(img.check_item_id))
                .OrderBy(img => img.check_item_image_sort_order)
                .ToListAsync();

            // Duplicate image files first (photos-first pattern); clean them up if the DB part fails.
            var copiedFiles = new List<string>();
            var pathCopyMap = new Dictionary<int, string>(); // source image id -> new relative path
            try
            {
                foreach (var img in sourceImages)
                {
                    if (string.IsNullOrEmpty(img.check_item_image_path)) continue;
                    var sourceDisk = Path.Combine(@"D:\S1_Images", img.check_item_image_path.TrimStart('/').Substring("Images/".Length));
                    if (!File.Exists(sourceDisk))
                    {
                        // Source file missing on disk — reuse the same path rather than failing the whole copy.
                        pathCopyMap[img.check_item_image_id] = img.check_item_image_path;
                        continue;
                    }
                    var newRelative = $"Images/PMCheckSheetImages/Example/{deptEnum}/{Guid.NewGuid()}{Path.GetExtension(sourceDisk)}";
                    var newDisk = Path.Combine(@"D:\S1_Images", newRelative.Substring("Images/".Length));
                    Directory.CreateDirectory(Path.GetDirectoryName(newDisk)!);
                    File.Copy(sourceDisk, newDisk);
                    copiedFiles.Add(newRelative);
                    pathCopyMap[img.check_item_image_id] = newRelative;
                }
            }
            catch (Exception ex)
            {
                foreach (var p in copiedFiles) DeleteInspectionPhoto(p);
                return (false, $"Failed to copy example images: {ex.Message}");
            }

            await using var tx = await _s1context.Database.BeginTransactionAsync();
            try
            {
                foreach (var src in sourceItems)
                {
                    var newItem = new MasCheckItemModel
                    {
                        check_item_dept = deptEnum,
                        map_work_center_id = targetWorkCenterId,
                        check_item_no = src.check_item_no,
                        check_item_name = src.check_item_name,
                        check_item_standard = src.check_item_standard,
                        check_item_require_photo = src.check_item_require_photo,
                        check_item_frequency = src.check_item_frequency,
                        check_item_sort_order = src.check_item_sort_order,
                        check_item_isactive = true,
                        created_by = employeeId,
                        created_date = DateTime.Now
                    };
                    _s1context.MasCheckItem.Add(newItem);
                    await _s1context.SaveChangesAsync();

                    foreach (var img in sourceImages.Where(x => x.check_item_id == src.check_item_id))
                    {
                        _s1context.MasCheckItemImage.Add(new MasCheckItemImageModel
                        {
                            check_item_id = newItem.check_item_id,
                            check_item_image_path = pathCopyMap.TryGetValue(img.check_item_image_id, out var newPath)
                                ? newPath : img.check_item_image_path,
                            check_item_image_caption = img.check_item_image_caption,
                            check_item_image_sort_order = img.check_item_image_sort_order,
                            created_by = employeeId,
                            created_date = DateTime.Now
                        });
                    }
                }
                await _s1context.SaveChangesAsync();
                await tx.CommitAsync();

                return (true, $"Copied {sourceItems.Count} check item(s) to the target machine.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                foreach (var p in copiedFiles) DeleteInspectionPhoto(p);
                return (false, $"Failed to copy check items: {ex.Message}");
            }
        }
    }
}

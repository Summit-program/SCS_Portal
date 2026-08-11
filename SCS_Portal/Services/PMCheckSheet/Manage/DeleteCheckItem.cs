using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.PMCheckSheet
{
    public partial class PMCheckSheetService
    {
        public async Task<(bool success, string message)> DeleteCheckItemAsync(int checkItemId, string employeeId)
        {
            var item = await _s1context.MasCheckItem.FirstOrDefaultAsync(i => i.check_item_id == checkItemId);
            if (item == null)
                return (false, "Check item not found.");

            // Items already answered on a submitted sheet must survive for history — deactivate instead.
            var inUse = await _s1context.TrnCheckSheetDetail.AsNoTracking()
                .AnyAsync(d => d.check_item_id == checkItemId);
            if (inUse)
            {
                if (!item.check_item_isactive)
                    return (false, "This item is already inactive. It cannot be deleted because it is used in submitted check sheets.");

                item.check_item_isactive = false;
                item.modified_by = employeeId;
                item.modified_date = DateTime.Now;
                await _s1context.SaveChangesAsync();
                return (true, "This item is used in submitted check sheets, so it was deactivated instead of deleted.");
            }

            var images = await _s1context.MasCheckItemImage
                .Where(img => img.check_item_id == checkItemId)
                .ToListAsync();

            await using var tx = await _s1context.Database.BeginTransactionAsync();
            try
            {
                // Two saves: EF has no configured relationship between these tables, so a single
                // batch may delete the item before its images and trip FK_MasCheckItemImage_CheckItem.
                _s1context.MasCheckItemImage.RemoveRange(images);
                await _s1context.SaveChangesAsync();
                _s1context.MasCheckItem.Remove(item);
                await _s1context.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return (false, $"Failed to delete check item: {ex.Message}");
            }

            foreach (var img in images)
                DeleteInspectionPhoto(img.check_item_image_path);

            return (true, "Check item deleted.");
        }
    }
}

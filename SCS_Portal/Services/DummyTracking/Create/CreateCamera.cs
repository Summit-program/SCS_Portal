using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService
    {
        public async Task<(bool success, string message)> CreateCameraAsync(string name, int? sortOrder, string employeeId)
        {
            name = (name ?? "").Trim();
            if (string.IsNullOrEmpty(name))
                return (false, "Camera name is required.");

            var duplicate = await _s1context.MasDummyCamera.AsNoTracking()
                .AnyAsync(c => c.dummy_camera_name == name);
            if (duplicate)
                return (false, $"Camera \"{name}\" already exists.");

            // Photo storage has exactly 6 columns (image1-6); a slot stays reserved even by an
            // inactive camera so its old photos keep the right label.
            var usedSlots = await _s1context.MasDummyCamera.AsNoTracking()
                .Select(c => c.dummy_camera_image_slot)
                .ToListAsync();
            var freeSlot = Enumerable.Range(1, 6).FirstOrDefault(s => !usedSlots.Contains(s));
            if (freeSlot == 0)
                return (false, "All 6 photo slots are taken. The system supports at most 6 cameras (photo columns image1-6). Rename or reactivate an existing camera instead.");

            _s1context.MasDummyCamera.Add(new MasDummyCameraModel
            {
                dummy_camera_name = name,
                dummy_camera_image_slot = freeSlot,
                dummy_camera_sort_order = sortOrder,
                dummy_camera_isactive = true,
                created_by = employeeId,
                created_date = DateTime.Now
            });
            await _s1context.SaveChangesAsync();

            return (true, $"Camera \"{name}\" created (photo slot {freeSlot}).");
        }
    }
}

using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Services.DummyTracking
{
    public class UpdateDummyTrackingRequest
    {
        public int dummy_tracking_id { get; set; }
        public int map_work_center_id { get; set; }
        public string? part { get; set; }
        public string? lot { get; set; }
        public int? qty { get; set; }
        public string operator_id { get; set; } = string.Empty;
        public string? remark { get; set; }
        public IFormFile? image1 { get; set; }
        public IFormFile? image2 { get; set; }
        public IFormFile? image3 { get; set; }
        public IFormFile? image4 { get; set; }
        public IFormFile? image5 { get; set; }
        public IFormFile? image6 { get; set; }
        public List<int> reason_cam_ids { get; set; } = new();
    }

    public partial class DummyTrackingService
    {
        public async Task<(bool success, string message)> UpdateAsync(UpdateDummyTrackingRequest request, string adjusterEmployeeId)
        {
            try
            {
                var record = await _s1context.TrnDummyTracking
                    .FirstOrDefaultAsync(t => t.dummy_tracking_id == request.dummy_tracking_id);

                if (record == null)
                    return (false, "Record not found.");

                if (record.dummy_tracking_status != "pending")
                    return (false, "Cannot edit a record that has already been approved or rejected.");

                var adjusterName = await GetEmployeeNameAsync(adjusterEmployeeId);

                var uploads = new[]
                {
                    request.image1, request.image2, request.image3,
                    request.image4, request.image5, request.image6
                };
                var existingImages = new[]
                {
                    record.dummy_tracking_image1, record.dummy_tracking_image2, record.dummy_tracking_image3,
                    record.dummy_tracking_image4, record.dummy_tracking_image5, record.dummy_tracking_image6
                };

                // Every camera on the (possibly newly picked) machine needs a photo — satisfied by a new
                // upload or by the one already stored in that slot, so editing a field doesn't force a re-shoot.
                var missing = (await GetRequiredCameraSlotsAsync(request.map_work_center_id))
                    .Where(c => c.slot < 1 || c.slot > uploads.Length
                                || ((uploads[c.slot - 1] == null || uploads[c.slot - 1]!.Length == 0)
                                    && string.IsNullOrEmpty(existingImages[c.slot - 1])))
                    .Select(c => c.name)
                    .ToList();
                if (missing.Any())
                    return (false, $"A photo is required for every camera on this machine. Missing: {string.Join(", ", missing)}.");

                record.map_work_center_id = request.map_work_center_id;
                record.dummy_tracking_part = string.IsNullOrWhiteSpace(request.part) ? null : request.part.Trim();
                record.dummy_tracking_lot = string.IsNullOrWhiteSpace(request.lot) ? null : request.lot.Trim();
                record.dummy_tracking_qty = request.qty;
                record.dummy_tracking_operator_id = request.operator_id;
                record.dummy_tracking_remark = string.IsNullOrWhiteSpace(request.remark) ? null : request.remark.Trim();
                record.modified_by = adjusterName;
                record.modified_date = DateTime.Now;

                // Read uploads into memory sequentially (IFormFile streams can't be read concurrently), then encode in
                // parallel. A null result means "no new photo" for that slot, so the existing image is kept.
                var imageBytes = new[]
                {
                    await ReadUploadAsync(uploads[0]),
                    await ReadUploadAsync(uploads[1]),
                    await ReadUploadAsync(uploads[2]),
                    await ReadUploadAsync(uploads[3]),
                    await ReadUploadAsync(uploads[4]),
                    await ReadUploadAsync(uploads[5])
                };
                var updatedPaths = await Task.WhenAll(imageBytes.Select(SavePhotoAsync));
                // For each replaced slot, delete the old file from disk before swapping in the new path.
                if (updatedPaths[0] != null) { DeleteDummyImage(record.dummy_tracking_image1); record.dummy_tracking_image1 = updatedPaths[0]; }
                if (updatedPaths[1] != null) { DeleteDummyImage(record.dummy_tracking_image2); record.dummy_tracking_image2 = updatedPaths[1]; }
                if (updatedPaths[2] != null) { DeleteDummyImage(record.dummy_tracking_image3); record.dummy_tracking_image3 = updatedPaths[2]; }
                if (updatedPaths[3] != null) { DeleteDummyImage(record.dummy_tracking_image4); record.dummy_tracking_image4 = updatedPaths[3]; }
                if (updatedPaths[4] != null) { DeleteDummyImage(record.dummy_tracking_image5); record.dummy_tracking_image5 = updatedPaths[4]; }
                if (updatedPaths[5] != null) { DeleteDummyImage(record.dummy_tracking_image6); record.dummy_tracking_image6 = updatedPaths[5]; }

                var existingReasons = _s1context.TrnDummyReason
                    .Where(r => r.dummy_tracking_id == record.dummy_tracking_id);
                _s1context.TrnDummyReason.RemoveRange(existingReasons);

                if (request.reason_cam_ids.Any())
                {
                    var reasons = request.reason_cam_ids.Select(camId => new TrnDummyReasonModel
                    {
                        dummy_tracking_id = record.dummy_tracking_id,
                        reason_cam_id = camId,
                        created_by = adjusterName,
                        created_date = DateTime.Now
                    }).ToList();
                    _s1context.TrnDummyReason.AddRange(reasons);
                }

                await _s1context.SaveChangesAsync();
                return (true, "Record updated successfully.");
            }
            catch (Exception ex)
            {
                return (false, $"An error occurred: {ex.Message}");
            }
        }
    }
}

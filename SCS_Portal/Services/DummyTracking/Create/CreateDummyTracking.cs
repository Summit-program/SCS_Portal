using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Services.DummyTracking
{
    public class CreateDummyTrackingRequest
    {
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
        public async Task<(bool success, string message)> CreateAsync(CreateDummyTrackingRequest request, string adjusterEmployeeId)
        {
            try
            {
                var now = DateTime.Now;

                var adjusterName = await GetEmployeeNameAsync(adjusterEmployeeId);

                // Read uploads into memory sequentially (IFormFile streams share one request buffer and can't be read
                // concurrently), then encode the 6 photos in parallel — WebP encoding is the slow, CPU-heavy part.
                var imageBytes = new[]
                {
                    await ReadUploadAsync(request.image1),
                    await ReadUploadAsync(request.image2),
                    await ReadUploadAsync(request.image3),
                    await ReadUploadAsync(request.image4),
                    await ReadUploadAsync(request.image5),
                    await ReadUploadAsync(request.image6)
                };
                var imagePaths = await Task.WhenAll(imageBytes.Select(SavePhotoAsync));
                var (image1Path, image2Path, image3Path, image4Path, image5Path, image6Path) =
                    (imagePaths[0], imagePaths[1], imagePaths[2], imagePaths[3], imagePaths[4], imagePaths[5]);

                var tracking = new TrnDummyTrackingModel
                {
                    map_work_center_id = request.map_work_center_id,
                    dummy_tracking_date = now,
                    dummy_tracking_part = string.IsNullOrWhiteSpace(request.part) ? null : request.part.Trim(),
                    dummy_tracking_lot = string.IsNullOrWhiteSpace(request.lot) ? null : request.lot.Trim(),
                    dummy_tracking_qty = request.qty,
                    dummy_tracking_adjuster_id = adjusterEmployeeId,
                    dummy_tracking_operator_id = request.operator_id,
                    dummy_tracking_result = false,
                    dummy_tracking_status = "pending",
                    dummy_tracking_image1 = image1Path,
                    dummy_tracking_image2 = image2Path,
                    dummy_tracking_image3 = image3Path,
                    dummy_tracking_image4 = image4Path,
                    dummy_tracking_image5 = image5Path,
                    dummy_tracking_image6 = image6Path,
                    dummy_tracking_remark = string.IsNullOrWhiteSpace(request.remark) ? null : request.remark.Trim(),
                    created_by = adjusterName,
                    created_date = now
                };

                _s1context.TrnDummyTracking.Add(tracking);
                await _s1context.SaveChangesAsync();

                if (request.reason_cam_ids.Any())
                {
                    var reasons = request.reason_cam_ids.Select(camId => new TrnDummyReasonModel
                    {
                        dummy_tracking_id = tracking.dummy_tracking_id,
                        reason_cam_id = camId,
                        created_by = adjusterName,
                        created_date = now
                    }).ToList();

                    _s1context.TrnDummyReason.AddRange(reasons);
                    await _s1context.SaveChangesAsync();
                }

                return (true, "Record saved successfully.");
            }
            catch (Exception ex)
            {
                return (false, $"An error occurred: {ex.Message}");
            }
        }
    }
}

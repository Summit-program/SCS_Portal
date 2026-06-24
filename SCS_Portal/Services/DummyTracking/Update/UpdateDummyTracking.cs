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

                record.map_work_center_id = request.map_work_center_id;
                record.dummy_tracking_part = string.IsNullOrWhiteSpace(request.part) ? null : request.part.Trim();
                record.dummy_tracking_lot = string.IsNullOrWhiteSpace(request.lot) ? null : request.lot.Trim();
                record.dummy_tracking_qty = request.qty;
                record.dummy_tracking_operator_id = request.operator_id;
                record.dummy_tracking_remark = string.IsNullOrWhiteSpace(request.remark) ? null : request.remark.Trim();
                record.modified_by = adjusterName;
                record.modified_date = DateTime.Now;

                if (request.image1 != null && request.image1.Length > 0)
                    record.dummy_tracking_image1 = await SavePhotoAsync(request.image1);
                if (request.image2 != null && request.image2.Length > 0)
                    record.dummy_tracking_image2 = await SavePhotoAsync(request.image2);
                if (request.image3 != null && request.image3.Length > 0)
                    record.dummy_tracking_image3 = await SavePhotoAsync(request.image3);
                if (request.image4 != null && request.image4.Length > 0)
                    record.dummy_tracking_image4 = await SavePhotoAsync(request.image4);
                if (request.image5 != null && request.image5.Length > 0)
                    record.dummy_tracking_image5 = await SavePhotoAsync(request.image5);
                if (request.image6 != null && request.image6.Length > 0)
                    record.dummy_tracking_image6 = await SavePhotoAsync(request.image6);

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

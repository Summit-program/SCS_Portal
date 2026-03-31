using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.ScrapRecorder
{
    public class UpdateScrapRequest
    {
        public int scrap_id { get; set; }
        public DateTime scrap_date { get; set; }
        public string scenario { get; set; } = string.Empty;
        public int machine { get; set; }
        public string? part_name { get; set; }
        public string? lot_number { get; set; }
        public string? woc { get; set; }
        public decimal? total_weight { get; set; }
        public decimal? tare_weight { get; set; }
        public decimal? tray_weight { get; set; }
        public decimal? ng_weight { get; set; }
        public decimal? ng_quantity { get; set; }
        public string calc_type { get; set; } = "weight";
        public string reason { get; set; } = string.Empty;
        public string? container_id { get; set; }
        public string? remark { get; set; }
        public bool? scrap_isdiscard { get; set; }
        public IFormFile? photo { get; set; }
        public IFormFile? checker_photo { get; set; }
    }
    public partial class ScrapRecorderService
    {
        public async Task<(bool success, string message)> UpdateScrapAsync(UpdateScrapRequest request, string employee_id)
        {
            var scrap = await _s1context.TrnScrap.FindAsync(request.scrap_id);
            if (scrap == null) return (false, "ไม่พบข้อมูล");

            // Calculate weights
            decimal? scrapWeight = null;
            decimal? ngQuantity = null;
            if (request.calc_type == "piece")
            {
                ngQuantity = request.ng_quantity;
                if (ngQuantity.HasValue && request.ng_weight.HasValue && request.ng_weight > 0)
                    scrapWeight = (ngQuantity.Value * request.ng_weight.Value) / 1000m;
            }
            else
            {
                if (request.total_weight.HasValue)
                    scrapWeight = request.total_weight.Value - (request.tare_weight ?? 0) - (request.tray_weight ?? 0);
                if (scrapWeight.HasValue && request.ng_weight.HasValue && request.ng_weight > 0)
                    ngQuantity = Math.Floor((scrapWeight.Value * 1000) / request.ng_weight.Value);
            }

            // Save new entry photo if provided
            if (request.photo != null && request.photo.Length > 0)
            {
                DeleteScrapImage(scrap.scrap_image_entry);
                scrap.scrap_image_entry = await SavePhotoAsync(request.photo);
            }

            // Save checker photo if provided
            if (request.checker_photo != null && request.checker_photo.Length > 0)
            {
                DeleteScrapImage(scrap.scrap_image_checker);
                scrap.scrap_image_checker = await SavePhotoAsync(request.checker_photo);
            }

            scrap.scrap_date = DateTimeHelper.ToUnspecified(request.scrap_date);
            scrap.scrap_category = Enum.Parse<scrap_category>(request.scenario);
            scrap.map_work_center_id = request.machine;
            scrap.scrap_part = string.IsNullOrWhiteSpace(request.part_name) ? null : request.part_name;
            scrap.scrap_lot = string.IsNullOrWhiteSpace(request.lot_number) ? null : request.lot_number;
            scrap.scrap_woc = string.IsNullOrWhiteSpace(request.woc) ? null : request.woc;
            scrap.scrap_total_weight = request.total_weight > 0 ? request.total_weight : null;
            scrap.scrap_tare_weight = request.tare_weight > 0 ? request.tare_weight : null;
            scrap.scrap_tray_weight = request.tray_weight > 0 ? request.tray_weight : null;
            scrap.scrap_weight = scrapWeight > 0 ? scrapWeight : null;
            scrap.scrap_ng_weight = request.ng_weight > 0 ? request.ng_weight : null;
            scrap.scrap_ng_quantity = ngQuantity > 0 ? ngQuantity : null;
            scrap.scrap_reason = request.reason;
            scrap.scrap_container_id = string.IsNullOrWhiteSpace(request.container_id) ? null : request.container_id;
            scrap.scrap_remark = string.IsNullOrWhiteSpace(request.remark) ? null : request.remark;
            var employeeName = await GetEmployeeNameAsync(employee_id);

            // Reset status to Pending so checker must re-approve after any edit
            scrap.scrap_status = scrap_status.pending;
            scrap.scrap_emp_id_checker = null;

            if (request.scrap_isdiscard.HasValue)
            {
                scrap.scrap_isdiscard = request.scrap_isdiscard.Value;
                scrap.scrap_ng_discard_date = request.scrap_isdiscard.Value ? DateTimeHelper.NowUnspecified : null;
            }
            scrap.modified_by = employeeName;
            scrap.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "อัปเดตข้อมูลสำเร็จ");
        }
    }
}

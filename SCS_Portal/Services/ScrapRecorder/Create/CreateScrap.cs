using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Services.ScrapRecorder
{
    public class CreateScrapRequest
    {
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
        public IFormFile? photo { get; set; }
        public bool? scrap_isdiscard { get; set; }
    }
    public partial class ScrapRecorderService
    {
        public async Task<(bool success, string message)> CreateScrapAsync(CreateScrapRequest request, string employee_id)
        {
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

            if (request.scenario == scrap_category.NG.ToString() && !request.reason.Contains("Mix", StringComparison.OrdinalIgnoreCase))
            {
                if (request.part_name.IsNullOrEmpty()) return (false, "กรุณาระบุ Part");
            }

            // Save image
            string? imagePath = null;
            if (request.photo != null && request.photo.Length > 0)
            {
                imagePath = await SavePhotoAsync(request.photo);
            }

            var employeeName = await GetEmployeeNameAsync(employee_id);
            var category = Enum.Parse<scrap_category>(request.scenario);

            // Prevent duplicate submissions: reject if an identical record was created within the last 30 seconds
            var cutoff = DateTimeHelper.NowUnspecified.AddSeconds(-60);
            var scrapDate = DateTimeHelper.ToUnspecified(request.scrap_date);
            var scrapPart = string.IsNullOrWhiteSpace(request.part_name) ? null : request.part_name;
            var scrapLot = string.IsNullOrWhiteSpace(request.lot_number) ? null : request.lot_number;
            var scrapWoc = string.IsNullOrWhiteSpace(request.woc) ? null : request.woc;
            var containerId = string.IsNullOrWhiteSpace(request.container_id) ? null : request.container_id;
            var scrapRemark = string.IsNullOrWhiteSpace(request.remark) ? null : request.remark;
            var totalWeight = request.total_weight > 0 ? request.total_weight : null;
            var tareWeight = request.tare_weight > 0 ? request.tare_weight : null;
            var trayWeight = request.tray_weight > 0 ? request.tray_weight : null;
            var ngWeight = request.ng_weight > 0 ? request.ng_weight : null;
            var storedScrapWeight = scrapWeight > 0 ? scrapWeight : null;
            var storedNgQuantity = ngQuantity > 0 ? ngQuantity : null;

            var duplicate = await _s1context.TrnScrap.AnyAsync(s =>
                s.scrap_emp_id == employee_id &&
                s.map_work_center_id == request.machine &&
                s.scrap_category == category &&
                s.scrap_date == scrapDate &&
                s.scrap_reason == request.reason &&
                s.scrap_part == scrapPart &&
                s.scrap_lot == scrapLot &&
                s.scrap_woc == scrapWoc &&
                s.scrap_total_weight == totalWeight &&
                s.scrap_tare_weight == tareWeight &&
                s.scrap_tray_weight == trayWeight &&
                s.scrap_ng_weight == ngWeight &&
                s.scrap_weight == storedScrapWeight &&
                s.scrap_ng_quantity == storedNgQuantity &&
                s.scrap_container_id == containerId &&
                s.scrap_remark == scrapRemark &&
                s.created_date >= cutoff);
            if (duplicate)
                return (false, "ข้อมูลซ้ำ กรุณารอสักครู่แล้วลองใหม่");

            var scrap = new TrnScrapModel
            {
                map_work_center_id = request.machine,
                scrap_date = DateTimeHelper.ToUnspecified(request.scrap_date),
                scrap_status = scrap_status.pending,
                scrap_part = string.IsNullOrWhiteSpace(request.part_name) ? null : request.part_name,
                scrap_lot = string.IsNullOrWhiteSpace(request.lot_number) ? null : request.lot_number,
                scrap_woc = string.IsNullOrWhiteSpace(request.woc) ? null : request.woc,
                scrap_category = category,
                scrap_isdiscard = category != scrap_category.NG ? true : (request.scrap_isdiscard ?? false),
                scrap_ng_discard_date = (category != scrap_category.NG || (request.scrap_isdiscard ?? false)) ? DateTimeHelper.NowUnspecified : null,
                scrap_total_weight = request.total_weight > 0 ? request.total_weight : null,
                scrap_tare_weight = request.tare_weight > 0 ? request.tare_weight : null,
                scrap_tray_weight = request.tray_weight > 0 ? request.tray_weight : null,
                scrap_weight = scrapWeight > 0 ? scrapWeight : null,
                scrap_ng_weight = request.ng_weight > 0 ? request.ng_weight : null,
                scrap_ng_quantity = ngQuantity > 0 ? ngQuantity : null,
                scrap_reason = request.reason,
                scrap_container_id = string.IsNullOrWhiteSpace(request.container_id) ? null : request.container_id,
                scrap_remark = string.IsNullOrWhiteSpace(request.remark) ? null : request.remark,
                scrap_emp_id = employee_id,
                scrap_image_entry = imagePath,
                created_by = employeeName,
                created_date = DateTimeHelper.NowUnspecified
            };

            _s1context.TrnScrap.Add(scrap);
            await _s1context.SaveChangesAsync();

            return (true, "บันทึกข้อมูลสำเร็จ");
        }
    }
}
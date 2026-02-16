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
        public string part_name { get; set; } = string.Empty;
        public string lot_number { get; set; } = string.Empty;
        public string? woc { get; set; }
        public decimal total_weight { get; set; }
        public decimal? tare_weight { get; set; }
        public decimal? tray_weight { get; set; }
        public decimal ng_weight { get; set; }
        public string reason { get; set; } = string.Empty;
        public string? container_id { get; set; }
        public string? remark { get; set; }
        public string? approver { get; set; }
        public IFormFile? photo { get; set; }
    }
    public partial class ScrapRecorderService
    {
        public async Task<(bool success, string message)> CreateScrapAsync(CreateScrapRequest request, string employee_id)
        {
            // Calculate weights
            decimal scrapWeight = request.total_weight - (request.tare_weight ?? 0) - (request.tray_weight ?? 0);
            decimal? ngQuantity = request.ng_weight > 0 ? Math.Floor((scrapWeight * 1000) / request.ng_weight) : 0;

            // Save image
            string? imagePath = null;
            if (request.photo != null && request.photo.Length > 0)
            {
                imagePath = await SavePhotoAsync(request.photo);
            }

            var scrap = new TrnScrapModel
            {
                map_work_center_id = request.machine,
                scrap_date = DateTimeHelper.ToUnspecified(request.scrap_date),
                scrap_status = scrap_status.pending,
                scrap_part = request.part_name,
                scrap_lot = request.lot_number,
                scrap_woc = request.woc,
                scrap_category = Enum.Parse<scrap_category>(request.scenario),
                scrap_total_weight = request.total_weight,
                scrap_tare_weight = request.tare_weight,
                scrap_tray_weight = request.tray_weight,
                scrap_weight = scrapWeight,
                scrap_ng_weight = request.ng_weight,
                scrap_ng_quantity = ngQuantity,
                scrap_reason = request.reason,
                scrap_container_id = request.container_id,
                scrap_remark = request.remark,
                scrap_emp_id = employee_id,
                scrap_image_entry = imagePath,
                scrap_emp_id_checker = request.approver,
                created_by = employee_id,
                created_date = DateTimeHelper.NowUnspecified
            };

            _s1context.TrnScrap.Add(scrap);
            await _s1context.SaveChangesAsync();

            return (true, "บันทึกข้อมูลสำเร็จ");
        }
    }
}

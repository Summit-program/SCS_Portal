using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Services.ServiceInterfaces
{
    public interface IScrapRecorderService
    {
        Task<(bool success, string message)> CreateScrapAsync(CreateScrapRequest request, string employee_id);
        Task<(bool success, string message)> UpdateScrapAsync(UpdateScrapRequest request, string employee_id);
        Task<(bool success, string message)> CheckScrapAsync(int scrap_id, IFormFile? checker_photo, string employee_id);
        ScrapDetailResponse? GetScrapById(int id);
        Task<(bool success, string message)> CreateMachineAsync(string machine, string dept, string employee_id);
        Task<(bool success, string message)> UpdateMachineAsync(int id, string machine, string dept, string employee_id);
        Task<(bool success, string message)> DeleteMachineAsync(int id);
        Task<(bool success, string message)> CreateScrapReasonAsync(string name, string dept, string category, string employee_id);
        Task<(bool success, string message)> UpdateScrapReasonAsync(int id, string name, string dept, string category, string employee_id);
        Task<(bool success, string message)> DeleteScrapReasonAsync(int id);
        Task<(bool success, string message, ScrapPrintModel? data)> GetScrapForPrintAsync(int scrapId);
        Task<(bool success, string message)> UpdateScrapPrintStatusAsync(int scrapId, string employee_id);
    }

    public class ScrapDetailResponse
    {
        public int scrap_id { get; set; }
        public DateTime scrap_date { get; set; }
        public string scrap_category { get; set; } = "";
        public int map_work_center_id { get; set; }
        public string scrap_part { get; set; } = "";
        public string scrap_lot { get; set; } = "";
        public string? scrap_woc { get; set; }
        public decimal? scrap_total_weight { get; set; }
        public decimal? scrap_tare_weight { get; set; }
        public decimal? scrap_tray_weight { get; set; }
        public decimal? scrap_weight { get; set; }
        public decimal scrap_ng_weight { get; set; }
        public decimal? scrap_ng_quantity { get; set; }
        public string scrap_reason { get; set; } = "";
        public string? scrap_container_id { get; set; }
        public string? scrap_remark { get; set; }
        public string? scrap_image_entry { get; set; }
        public string? scrap_emp_id { get; set; }
        public string? dept { get; set; }
        public string? machine { get; set; }
        public string? recorder_name { get; set; }
        
    }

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

    public class UpdateScrapRequest
    {
        public int scrap_id { get; set; }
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
        public IFormFile? checker_photo { get; set; }
    }

}

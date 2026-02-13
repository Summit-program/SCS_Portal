using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Services.ServiceInterfaces
{
    public interface IScrapRecorderService
    {
        Task<(bool success, string message)> CreateScrapAsync(CreateScrapRequest request, string employee_id);
        Task<(bool success, string message)> UpdateScrapAsync(UpdateScrapRequest request, string employee_id);
        Task<(bool success, string message)> CheckScrapAsync(int scrap_id, IFormFile? checker_photo, string employee_id);
        Task<(bool success, string message, ScrapPrintModel? data)> GetScrapForPrintAsync(int scrapId);
        Task<(bool success, string message)> UpdateScrapPrintStatusAsync(int scrapId);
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

using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Services.ScrapRecorder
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
        Task<(bool success, string message)> DeleteScrapAsync(int id);
        Task<(bool success, string message)> DeleteScrapReasonAsync(int id);
        Task<(bool success, string message, ScrapPrintModel? data)> GetScrapForPrintAsync(int scrapId);
        Task<(byte[] bytes, string fileName)> GetMachineQrPdfAsync(string? dept = null, string? machine = null);
        Task<(bool success, string message)> UpdateScrapPrintStatusAsync(int scrapId, string employee_id);
    }
}

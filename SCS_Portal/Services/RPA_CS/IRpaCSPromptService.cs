using SCS_Portal.Models.RPA_CS;

namespace SCS_Portal.Services.RPA_CS
{
    public interface IRpaCSPromptService
    {
        RpaCSPromptDatatableResponse GetDatatable(RpaCSPromptDatatableParams p);
        Task<(bool success, string message)> CreateAsync(RpaCSPromptRequest req, string employee_id);
        Task<(bool success, string message)> UpdateAsync(RpaCSPromptRequest req, string employee_id);
        Task<(bool success, string message)> DeleteAsync(int id);
        MasRpaCSPromptModel? GetActivePrompt(string customerShortname, string docType);
    }
}

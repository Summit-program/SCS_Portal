using SCS_Portal.Models.Odoo;

namespace SCS_Portal.Services.StockCount.StockCountFG
{
    public interface IStockCountFGService
    {
        List<string> GetDeptList();
        StockCountFGDatatableResponse GetDatatable(StockCountFGDatatableParams p);
        Task<(bool success, string? partName, string message)> GetOdooProductAsync(string code);
        Task<(bool success, string message)> CreateStockCountAsync(TrnStockCountModel req, string employeeId);
        Task<(bool success, string message)> UpdateStockCountAsync(TrnStockCountModel req, string employeeId);
        Task<(bool success, string message)> DeleteStockCountAsync(int id);
        Task<(bool success, List<PreviewImportRow>? rows, string message)> PreviewImportAsync(IFormFile file);
        Task<(bool success, int imported, int skipped, string message)> ConfirmImportAsync(string rows, string employeeId);
    }
}

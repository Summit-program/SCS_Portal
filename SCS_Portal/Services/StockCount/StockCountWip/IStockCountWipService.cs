using SCS_Portal.Models.Odoo;

namespace SCS_Portal.Services.StockCount.StockCountWip
{
    public interface IStockCountWipService
    {
        List<string> GetDeptList();
        StockCountWipDatatableResponse GetDatatable(StockCountWipDatatableParams p);
        Task<(bool success, string message)> CreateStockCountWipAsync(TrnStockCountWipModel req, string employeeId);
        Task<(bool success, string message)> UpdateStockCountWipAsync(TrnStockCountWipModel req, string employeeId);
        Task<(bool success, string message)> DeleteStockCountWipAsync(int id);
    }
}

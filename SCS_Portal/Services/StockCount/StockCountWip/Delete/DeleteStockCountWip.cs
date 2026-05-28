namespace SCS_Portal.Services.StockCount.StockCountWip
{
    public partial class StockCountWipService
    {
        public async Task<(bool success, string message)> DeleteStockCountWipAsync(int id)
        {
            var record = await _s1context.TrnStockCountWip.FindAsync(id);
            if (record == null) return (false, "Record not found.");
            _s1context.TrnStockCountWip.Remove(record);
            await _s1context.SaveChangesAsync();
            return (true, "Record deleted.");
        }
    }
}

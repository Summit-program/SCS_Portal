namespace SCS_Portal.Services.StockCount.StockCountFG
{
    public partial class StockCountFGService
    {
        public async Task<(bool success, string message)> DeleteStockCountAsync(int id)
        {
            var record = await _s1context.TrnStockCount.FindAsync(id);
            if (record == null) return (false, "Record not found.");
            _s1context.TrnStockCount.Remove(record);
            await _s1context.SaveChangesAsync();
            return (true, "Record deleted.");
        }
    }
}

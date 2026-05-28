namespace SCS_Portal.Services.StockCount.StockCountWip
{
    public partial class StockCountWipService
    {
        public List<string> GetDeptList()
        {
            var map = _employeeLookup.GetDeptMap();
            return _s1context.TrnStockCountWip
                .Where(r => r.created_by != null).Select(r => r.created_by!).Distinct().ToList()
                .Where(n => map.ContainsKey(n)).Select(n => map[n])
                .Where(d => !string.IsNullOrEmpty(d)).Distinct().OrderBy(d => d).ToList();
        }
    }
}

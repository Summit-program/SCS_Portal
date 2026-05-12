namespace SCS_Portal.Services.Odoo.Product
{
    public interface IProductTemplateService
    {
        Task<Dictionary<int, (string Boi, string Barcode, string PartType)>> FetchAnalyticAccountsAsync(List<int> productIds, OdooRpcClient rpc);
    }
}

namespace SCS_Portal.Services.Odoo.Product
{
    public interface IProductService
    {
        Task<Dictionary<int, string>> FetchDefaultCodesAsync(List<int> productIds, OdooRpcClient rpc);
    }
}

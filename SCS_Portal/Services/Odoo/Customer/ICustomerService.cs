namespace SCS_Portal.Services.Odoo.Customer
{
    public interface ICustomerService
    {
        Task<Dictionary<int, string>> FetchCustomerGroupsAsync(List<int> partnerIds, OdooRpcClient rpc);
    }
}

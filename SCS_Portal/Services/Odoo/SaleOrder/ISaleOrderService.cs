using SCS_Portal.Services.Odoo.InvoiceReport;

namespace SCS_Portal.Services.Odoo.SaleOrder
{
    public interface ISaleOrderService
    {
        Task<SaleOrderFetchResult> FetchAsync(OdooInvoiceQuery q, OdooRpcClient rpc, List<int>? matchingInvIds = null);
    }
}

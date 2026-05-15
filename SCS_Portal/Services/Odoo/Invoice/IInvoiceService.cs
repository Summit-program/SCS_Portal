using SCS_Portal.Services.Odoo.InvoiceReport;

namespace SCS_Portal.Services.Odoo.Invoice
{
    public interface IInvoiceService
    {
        Task<InvoiceFetchResult> FetchAsync(OdooInvoiceQuery q, List<int> allInvIds, OdooRpcClient rpc, HashSet<int>? matchingSoLineIds = null);
        Task<List<int>?> GetMatchingInvIdsAsync(OdooInvoiceQuery q, OdooRpcClient rpc);
    }
}

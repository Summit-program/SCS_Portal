using SCS_Portal.Models.Odoo.Invoice;
using SCS_Portal.Models.Odoo.SaleOrder;

namespace SCS_Portal.Services.Odoo.InvoiceReport
{
    public interface IInvoiceReportService
    {
        Task<OdooInvoicesResult> GetInvoicesAsync(OdooInvoiceQuery q);
    }

    public class OdooInvoiceQuery
    {
        public string? SoName { get; set; }
        public string? Customer { get; set; }
        public string? Product { get; set; }
        public string? Invoice { get; set; }
        public string? InvDeliveryFrom { get; set; }
        public string? InvDeliveryTo { get; set; }
        public string? SoDeliveryFrom { get; set; }
        public string? SoDeliveryTo { get; set; }
        public string? InvShippingFrom { get; set; }
        public string? InvShippingTo { get; set; }
    }

    public class OdooInvoicesResult
    {
        public int SoCount { get; set; }
        public int SoWithInvoices { get; set; }
        public int TotalInvoices { get; set; }
        public int TotalSoLines { get; set; }
        public List<OdooSaleOrderDto> SaleOrders { get; set; } = new();
        public List<OdooSoLineDto> SoLines { get; set; } = new();
    }
}
using SCS_Portal.Models.Odoo.Invoice;

namespace SCS_Portal.Models.Odoo.SaleOrder
{
    public class OdooSaleOrderDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string SoDate { get; set; } = "";
        public string CustomerFullName { get; set; } = "";
        public string CustomerShortName { get; set; } = "";
        public string CustomerGroup { get; set; } = "";
        public string CustomerRef { get; set; } = "";
        public string Po { get; set; } = "";
        public string ShippingAddress { get; set; } = "";
        public string NoteForPicking { get; set; } = "";
        public string DeliveryStatus { get; set; } = "";
        public string CalcDeliveryStatus { get; set; } = "";
        public string InvoiceStatus { get; set; } = "";
        public decimal TotalOrdered { get; set; }
        public decimal TotalDelivered { get; set; }
        public string CommitmentDate { get; set; } = "";
        public List<OdooInvoiceLineDto> Lines { get; set; } = new();
        public List<OdooInvoiceDto> Invoices { get; set; } = new();
    }
    public class OdooSoLineDto
    {
        public string SoName { get; set; } = "";
        public string SoDate { get; set; } = "";
        public string CustomerFullName { get; set; } = "";
        public string CustomerShortName { get; set; } = "";
        public string CustomerRef { get; set; } = "";
        public string Po { get; set; } = "";
        public string ShippingAddress { get; set; } = "";
        public string NoteForPicking { get; set; } = "";
        public string Description { get; set; } = "";
        public string CommitmentDate { get; set; } = "";
        public string ProductName { get; set; } = "";
        public string ScsPartName { get; set; } = "";
        public decimal Quantity { get; set; }
        public string Uom { get; set; } = "";
        public decimal UnitPrice { get; set; }
        public decimal LineAmount { get; set; }
        public decimal PriceSubtotal { get; set; }
        public decimal PriceTax { get; set; }
        public decimal PriceTotal { get; set; }
    }
}

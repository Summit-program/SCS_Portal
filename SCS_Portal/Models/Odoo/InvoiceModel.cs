namespace SCS_Portal.Models.Odoo.Invoice
{
    public class OdooLineInvoiceDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string InvoiceDate { get; set; } = "";
        public string InvoiceDateDue { get; set; } = "";
        public string State { get; set; } = "";
        public string PaymentState { get; set; } = "";
        public decimal AmountTotal { get; set; }
        public string Currency { get; set; } = "";
    }

    public class OdooInvoiceLineDto
    {
        public int SlId { get; set; }
        public string ProductName { get; set; } = "";
        public string ScsPartName { get; set; } = "";
        public string Description { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal QtyDelivered { get; set; }
        public decimal QtyInvoiced { get; set; }
        public decimal InvoicedQty { get; set; }
        public string CommitmentDate { get; set; } = "";
        public string Uom { get; set; } = "";
        public decimal UnitPrice { get; set; }
        public decimal LineAmount { get; set; }
        public decimal PriceSubtotal { get; set; }
        public decimal PriceTax { get; set; }
        public decimal PriceTotal { get; set; }
        public List<OdooLineInvoiceDto> Invoices { get; set; } = new();
    }

    public class OdooInvoiceDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Ref { get; set; } = "";
        public string InvoiceDate { get; set; } = "";
        public string InvoiceDateDue { get; set; } = "";
        public string State { get; set; } = "";
        public string PaymentState { get; set; } = "";
        public decimal TotalQty { get; set; }
        public decimal DeliveredQty { get; set; }
        public decimal AmountUntaxed { get; set; }
        public decimal AmountTotal { get; set; }
        public string Currency { get; set; } = "";
        public string CommitmentDate { get; set; } = "";
        public List<OdooInvoiceLineDto> Lines { get; set; } = new();
        public List<OdooAccountingLineDto> AccountingLines { get; set; } = new();
    }

    public class OdooAccountingLineDto
    {
        public int MoveLineId { get; set; }
        public string Description { get; set; } = "";
        public string Barcode { get; set; } = "";
        public string PartType { get; set; } = "";
        public string ItemCode { get; set; } = "";
        public string ProductName { get; set; } = "";
        public string ScsPartName { get; set; } = "";
        public string Boi { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal PriceUnit { get; set; }
        public decimal PriceSubtotal { get; set; }
        public decimal PriceTax { get; set; }
        public decimal PriceTotal { get; set; }
        public string AccountName { get; set; } = "";
    }
}

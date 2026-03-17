using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.RPA_CS
{
    public class TrnSaleOrderModel : BaseModel
    {
        [Key]
        public int sale_order_id { get; set; }
        public int? sale_order_odoo_id { get; set; }
        public string? sale_order_name { get; set; }
        public string? sale_order_po_number { get; set; }
        public DateOnly? sale_order_date { get; set; }
        public int? sale_order_partner_id { get; set; }
        public string? sale_order_partner_name { get; set; }
        public int? sale_order_pricelist_id { get; set; }
        public int? sale_order_payment_term_id { get; set; }
        public string? sale_order_payment_term { get; set; }
        public string? sale_order_status { get; set; }
        public string? sale_order_error_message { get; set; }
        public string? sale_order_ai_message { get; set; }

        public ICollection<TrnSaleOrderLineModel> SaleOrderLines { get; set; } = new List<TrnSaleOrderLineModel>();
    }
}

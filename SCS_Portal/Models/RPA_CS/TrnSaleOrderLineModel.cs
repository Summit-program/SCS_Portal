using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.RPA_CS
{
    public class TrnSaleOrderLineModel : BaseModel
    {
        [Key]
        public int sale_order_line_id { get; set; }
        public int sale_order_id { get; set; }
        public int? sale_order_line_odoo_id { get; set; }
        public int? sale_order_line_product_id { get; set; }
        public string? sale_order_line_product_name { get; set; }
        public string? sale_order_line_part_number { get; set; }
        public int? sale_order_line_product_template_id { get; set; }
        public string? sale_order_line_product_template_name { get; set; }
        public decimal? sale_order_line_qty { get; set; }
        public int? sale_order_line_uom_id { get; set; }
        public string? sale_order_line_uom { get; set; }
        public decimal? sale_order_line_unit_price { get; set; }
        public decimal? sale_order_line_discount { get; set; }
        public int? sale_order_line_tax_id { get; set; }
        public decimal? sale_order_line_tax { get; set; }
        public decimal? sale_order_line_subtotal { get; set; }
        public decimal? sale_order_line_total { get; set; }
        public TrnSaleOrderModel? SaleOrder { get; set; }
    }
}

using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.RPA_CS;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<TrnSaleOrderModel> TrnSaleOrder { get; set; }
        public DbSet<TrnSaleOrderLineModel> TrnSaleOrderLine { get; set; }
    }
}

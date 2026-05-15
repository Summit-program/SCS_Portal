using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Odoo;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<TrnStockCountModel> TrnStockCount { get; set; }
    }
}

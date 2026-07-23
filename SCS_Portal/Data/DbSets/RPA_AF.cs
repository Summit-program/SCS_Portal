using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.RPA_AF;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<TrnRpaAFModel> TrnRpaAF { get; set; }
    }
}

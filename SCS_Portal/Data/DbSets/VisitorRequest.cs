using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.VisitorRequest;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<TrnVisitorRequestModel> TrnVisitorRequest { get; set; }
        public DbSet<TrnVisitorListModel> TrnVisitorList { get; set; }
        public DbSet<TrnVisitorMaterialModel> TrnVisitorMaterial { get; set; }
        public DbSet<TrnVisitorSHEModel> TrnVisitorSHE { get; set; }
    }
}

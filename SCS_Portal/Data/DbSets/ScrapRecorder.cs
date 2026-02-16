using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<MasMapWorkCenterModel> MasMapWorkCenter { get; set; }
        public DbSet<MasScrapReasonModel> MasScrapReason { get; set; }
        public DbSet<TrnScrapModel> TrnScrap { get; set; }
    }
}

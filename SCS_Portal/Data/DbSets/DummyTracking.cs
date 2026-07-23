using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.DummyTracking;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<MasMapReasonCamModel> MasMapReasonCam { get; set; }
        public DbSet<MasDummyCameraModel> MasDummyCamera { get; set; }
        public DbSet<MasDummyCameraExcludeModel> MasDummyCameraExclude { get; set; }
        public DbSet<TrnDummyTrackingModel> TrnDummyTracking { get; set; }
        public DbSet<TrnDummyReasonModel> TrnDummyReason { get; set; }
    }
}

using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<MasCheckItemModel> MasCheckItem { get; set; }
        public DbSet<MasCheckItemImageModel> MasCheckItemImage { get; set; }
        public DbSet<MasCheckResultModel> MasCheckResult { get; set; }
        public DbSet<TrnCheckSheetModel> TrnCheckSheet { get; set; }
        public DbSet<TrnCheckSheetDetailModel> TrnCheckSheetDetail { get; set; }
    }
}

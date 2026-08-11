using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.TigerEHR;

namespace SCS_Portal.Data
{
    public class ApplicationDBContext : DbContext
    {
        public ApplicationDBContext(DbContextOptions<ApplicationDBContext> options) : base(options)
        {
            ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        }

        public DbSet<ADM_UserPwsModel> ADM_UserPws { get; set; }
        public DbSet<PNT_PersonModel> PNT_Person { get; set; }
        public DbSet<PNM_DeptModel> PNM_Dept { get; set; }
        public DbSet<PNM_InitialModel> PNM_Initial { get; set; }
        public DbSet<PNT_PersonDetailModel> PNT_PersonDetail { get; set; }
        public DbSet<PNM_PositionModel> PNM_Position { get; set; }
        public DbSet<PNM_GroupModel> PNM_Group { get; set; }
        public DbSet<TAM_ApproveGroupModel> TAM_ApproveGroup { get; set; }
        public DbSet<TAM_HolidayModel> TAM_Holiday { get; set; }

    }
}

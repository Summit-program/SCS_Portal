using SCS_Portal.Models;

using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Data
{
    public class ApplicationDBContext : DbContext
    {
        public ApplicationDBContext(DbContextOptions<ApplicationDBContext> options) : base(options)
        {

        }

        public DbSet<ADM_UserPwsModel> ADM_UserPws { get; set; }
        public DbSet<PNT_PersonModel> PNT_Person { get; set; }
        public DbSet<PNM_DeptModel> PNM_Dept { get; set; }
        public DbSet<PNM_Initial> PNM_Initial { get; set; }
        public DbSet<PNT_PersonDetail> PNT_PersonDetail { get; set; }

        

    }
}

using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext : DbContext
    {
        public S1DigitalizeDBContext(DbContextOptions<S1DigitalizeDBContext> options) : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(S1DigitalizeDBContext).Assembly);
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Permission;

namespace SCS_Portal.Data.Configurations.Permission
{
    public class MasAuthorizeConfiguration : IEntityTypeConfiguration<MasAuthorizeModel>
    {
        public void Configure(EntityTypeBuilder<MasAuthorizeModel> builder)
        {
            builder.ToTable("MasAuthorize");
            builder.HasOne(a => a.Role)
                   .WithMany()
                   .HasForeignKey(a => a.role_id)
                   .IsRequired(false);
        }
    }
}

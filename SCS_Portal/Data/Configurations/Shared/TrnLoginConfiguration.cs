using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data.Configurations.Shared
{
    public class TrnLoginConfiguration : IEntityTypeConfiguration<TrnLoginModel>
    {
        public void Configure(EntityTypeBuilder<TrnLoginModel> builder)
        {
            builder.ToTable("TrnLogin");

            builder.HasKey(e => e.login_id);
        }
    }
}

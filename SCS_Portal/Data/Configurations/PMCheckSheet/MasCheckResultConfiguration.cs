using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.PMCheckSheet;

namespace SCS_Portal.Data.Configurations.PMCheckSheet
{
    public class MasCheckResultConfiguration : IEntityTypeConfiguration<MasCheckResultModel>
    {
        public void Configure(EntityTypeBuilder<MasCheckResultModel> builder)
        {
            builder.ToTable("MasCheckResult");
            builder.HasIndex(e => e.check_result_symbol).IsUnique();
        }
    }
}

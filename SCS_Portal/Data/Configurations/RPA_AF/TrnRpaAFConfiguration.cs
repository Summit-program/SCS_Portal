using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.RPA_AF;

namespace SCS_Portal.Data.Configurations.RPA_AF
{
    public class TrnRpaAFConfiguration : IEntityTypeConfiguration<TrnRpaAFModel>
    {
        public void Configure(EntityTypeBuilder<TrnRpaAFModel> builder)
        {
            builder.ToTable("TrnRpaAF");
        }
    }
}

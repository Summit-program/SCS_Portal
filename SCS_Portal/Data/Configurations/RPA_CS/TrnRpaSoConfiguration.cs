using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.RPA_CS;

namespace SCS_Portal.Data.Configurations.RPA_CS
{
    public class TrnRpaSoConfiguration : IEntityTypeConfiguration<TrnRpaSoModel>
    {
        public void Configure(EntityTypeBuilder<TrnRpaSoModel> builder)
        {
            builder.ToTable("TrnRpaSO");
        }
    }
}

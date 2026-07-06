using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.VisitorRequest;

namespace SCS_Portal.Data.Configurations.VisitorRequest
{
    public class TrnVisitorMaterialConfiguration : IEntityTypeConfiguration<TrnVisitorMaterialModel>
    {
        public void Configure(EntityTypeBuilder<TrnVisitorMaterialModel> builder)
        {
            builder.ToTable("TrnVisitorMaterial");
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.VisitorRequest;

namespace SCS_Portal.Data.Configurations.VisitorRequest
{
    public class TrnVisitorRequestConfiguration : IEntityTypeConfiguration<TrnVisitorRequestModel>
    {
        public void Configure(EntityTypeBuilder<TrnVisitorRequestModel> builder)
        {
            builder.ToTable("TrnVisitorRequest");
        }
    }
}

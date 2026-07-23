using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.VisitorRequest;

namespace SCS_Portal.Data.Configurations.VisitorRequest
{
    public class TrnVisitorListConfiguration : IEntityTypeConfiguration<TrnVisitorListModel>
    {
        public void Configure(EntityTypeBuilder<TrnVisitorListModel> builder)
        {
            builder.ToTable("TrnVisitorList");
        }
    }
}

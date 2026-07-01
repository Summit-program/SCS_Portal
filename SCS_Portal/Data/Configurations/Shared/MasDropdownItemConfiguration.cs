using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data.Configurations.Shared
{
    public class MasDropdownItemConfiguration : IEntityTypeConfiguration<MasDropdownItemModel>
    {
        public void Configure(EntityTypeBuilder<MasDropdownItemModel> builder)
        {
            builder.HasOne(i => i.Group)
                .WithMany(g => g.Items)
                .HasForeignKey(i => i.dropdown_group_id)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}

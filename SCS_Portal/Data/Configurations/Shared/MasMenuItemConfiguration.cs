using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data.Configurations.Shared
{
    public class MasMenuItemConfiguration : IEntityTypeConfiguration<MasMenuItemModel>
    {
        public void Configure(EntityTypeBuilder<MasMenuItemModel> builder)
        {
            builder.HasOne(i => i.Module)
                .WithMany(m => m.MenuItems)
                .HasForeignKey(i => i.menu_module_id);

            builder.HasOne(i => i.Permission)
                .WithMany()
                .HasForeignKey(i => i.menu_item_permission_code)
                .IsRequired(false);
        }
    }
}

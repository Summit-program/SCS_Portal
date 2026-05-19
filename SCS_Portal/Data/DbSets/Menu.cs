using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<MasRoleModel> MasRole { get; set; }
        public DbSet<MasPermissionModel> MasPermission { get; set; }
        public DbSet<MasRolePermissionModel> MasRolePermission { get; set; }
        public DbSet<MasMenuModuleModel> MasMenuModule { get; set; }
        public DbSet<MasMenuItemModel> MasMenuItem { get; set; }
        public DbSet<MasPersonPermissionModel> MasPersonPermission { get; set; }
    }
}

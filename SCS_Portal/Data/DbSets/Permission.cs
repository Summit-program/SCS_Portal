using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Permission;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<MasAuthorizeModel> MasAuthorize { get; set; }
        public DbSet<MasRoleModel> MasRole { get; set; }
        public DbSet<MasPermissionModel> MasPermission { get; set; }
        public DbSet<MasRolePermissionModel> MasRolePermission { get; set; }
        public DbSet<MasPersonPermissionModel> MasPersonPermission { get; set; }
        public DbSet<MasDepartmentPermissionModel> MasDepartmentPermission { get; set; }
    }
}

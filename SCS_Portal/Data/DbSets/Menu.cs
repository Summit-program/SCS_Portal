using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<MasMenuModuleModel> MasMenuModule { get; set; }
        public DbSet<MasMenuItemModel> MasMenuItem { get; set; }
    }
}

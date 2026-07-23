using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<MasDropdownGroupModel> MasDropdownGroup { get; set; }
        public DbSet<MasDropdownItemModel> MasDropdownItem { get; set; }
    }
}

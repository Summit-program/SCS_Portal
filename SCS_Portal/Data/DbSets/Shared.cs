using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.CarBooking;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<MasAuthorizeModel> MasAuthorize { get; set; }
    }
}

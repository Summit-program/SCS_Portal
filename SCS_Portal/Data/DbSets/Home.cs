using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Models.Shared;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<TrnLoginModel> TrnLogin { get; set; }
    }
}

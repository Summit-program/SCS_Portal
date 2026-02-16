using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.CarBooking
{
    public partial class CarBookingService : ICarBookingService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;

        public CarBookingService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
        }


        
    }
}

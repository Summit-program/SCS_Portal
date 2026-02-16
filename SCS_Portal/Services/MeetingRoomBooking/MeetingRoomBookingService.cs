using SCS_Portal.Data;

namespace SCS_Portal.Services.MeetingRoomBooking
{
    public partial class MeetingRoomBookingService : IMeetingRoomBookingService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;

        public MeetingRoomBookingService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
        }
    }
}

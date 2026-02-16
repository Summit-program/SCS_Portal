using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.MeetingRoomBooking
{
    public partial class MeetingRoomBookingService
    {
        public async Task<(bool success, string message)> UpdateBookingStatusAsync(int booking_id, string status, string employee_id)
        {
            var booking = await _s1context.TrnBooking.FindAsync(booking_id);
            if (booking == null)
            {
                return (false, "Booking not found");
            }

            if (!Enum.TryParse<booking_request_status_type>(status, out var newStatus))
            {
                return (false, "Invalid status value");
            }

            if (newStatus == booking_request_status_type.canceled && booking.booking_from <= DateTime.Now)
            {
                return (false, "Cannot cancel a booking that has already started or passed");
            }

            if (!int.TryParse(employee_id, out int emp_id))
            {
                return (false, "Invalid employee ID");
            }

            booking.booking_request_status = newStatus;

            var modifier = await _tigercontext.PNT_Person
                .FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            var modifierName = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;

            booking.booking_approved_by = emp_id;

            var now = DateTime.Now;
            booking.booking_approved_on = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);
            booking.modified_by = modifierName;
            booking.modified_date = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);

            await _s1context.SaveChangesAsync();

            return (true, $"Booking status updated to {status}");
        }
    }
}

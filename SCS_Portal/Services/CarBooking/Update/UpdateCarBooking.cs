using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.CarBooking
{
    public class UpdateCarBookingRequest
    {
        public int car_booking_id { get; set; }
        public string car_booking_title { get; set; } = string.Empty;
        public DateTime car_booking_from { get; set; }
        public DateTime car_booking_to { get; set; }
        public string? car_booking_reason { get; set; }
    }
    public partial class CarBookingService
    {
        public async Task<(bool success, string message)> UpdateCarBookingAsync(UpdateCarBookingRequest request, string employee_id)
        {
            var booking = await _s1context.TrnCarBooking.FindAsync(request.car_booking_id);
            if (booking == null)
            {
                return (false, "Booking not found");
            }

            if (string.IsNullOrEmpty(employee_id) || !int.TryParse(employee_id, out int emp_id))
            {
                return (false, "Employee ID not found in session");
            }

            // Verify user owns this booking
            if (booking.emp_id != emp_id)
            {
                return (false, "You can only edit your own bookings");
            }

            // Check for time overlap with other bookings for the same car (excluding current booking)
            var overlappingBooking = await _s1context.TrnCarBooking
                .Where(b => b.car_id == booking.car_id)
                .Where(b => b.car_booking_id != request.car_booking_id)
                .Where(b => b.car_booking_request_status == booking_request_status_type.pending ||
                            b.car_booking_request_status == booking_request_status_type.approved)
                .Where(b => request.car_booking_from < (b.car_returned_date ?? b.car_booking_to) && request.car_booking_to > b.car_booking_from)
                .FirstOrDefaultAsync();

            if (overlappingBooking != null)
            {
                var culture = System.Globalization.CultureInfo.InvariantCulture;
                return (false, $"This car is already booked from {overlappingBooking.car_booking_from.ToString("d MMM, HH:mm yyyy", culture)} to {overlappingBooking.car_booking_to.ToString("d MMM, HH:mm yyyy", culture)}. Please choose a different time.");
            }

            booking.car_booking_title = request.car_booking_title;
            booking.car_booking_from = request.car_booking_from;
            booking.car_booking_to = request.car_booking_to;
            booking.car_booking_reason = request.car_booking_reason;

            var modifier = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            booking.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;
            booking.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();

            return (true, "Car booking updated successfully");
        }
    }
}

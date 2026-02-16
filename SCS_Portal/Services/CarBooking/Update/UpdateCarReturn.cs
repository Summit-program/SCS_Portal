using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;


namespace SCS_Portal.Services.CarBooking
{
    public class UpdateCarReturnRequest
    {
        public int car_booking_id { get; set; }
        public int car_mileage_after { get; set; }
        public DateTime car_returned_date { get; set; }
    }
    public partial class CarBookingService
    {
        public async Task<(bool success, string message)> UpdateCarReturn(UpdateCarReturnRequest request, string employee_id)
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
                return (false, "You can only update your own bookings");
            }

            // Check if already returned
            if (booking.car_mileage_after > 0)
            {
                return (false, "This booking has already been marked as returned");
            }

            // Validate mileage
            if (request.car_mileage_after < booking.car_mileage_before)
            {
                return (false, "Mileage after must be greater than mileage before");
            }

            if (request.car_returned_date < booking.car_booking_from)
            {
                return (false, "Cannot return before start time");
            }

            if (request.car_returned_date > DateTime.Now)
            {
                return (false, "Cannot return in the future");
            }

            var modifier = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            var modifierName = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;

            booking.car_mileage_after = request.car_mileage_after;
            booking.car_returned_date = request.car_returned_date;
            booking.modified_by = modifierName;
            booking.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();

            var futureBookings = await _s1context.TrnCarBooking
                .Where(b => b.car_id == booking.car_id &&
                           b.car_booking_from >= (booking.car_returned_date ?? booking.car_booking_to) &&
                           b.car_booking_id != booking.car_booking_id)
                .OrderBy(b => b.car_booking_from)
                .ToListAsync();

            foreach (var futureBooking in futureBookings)
            {
                var latestBeforeFuture = await _s1context.TrnCarBooking
                    .Where(b => b.car_id == booking.car_id &&
                               (b.car_returned_date ?? b.car_booking_to) <= futureBooking.car_booking_from &&
                               b.car_mileage_after > 0)
                    .OrderByDescending(b => b.car_returned_date ?? b.car_booking_to)
                    .FirstOrDefaultAsync();

                if (latestBeforeFuture != null)
                {
                    futureBooking.car_mileage_before = latestBeforeFuture.car_mileage_after;
                    futureBooking.modified_by = modifierName;
                    futureBooking.modified_date = DateTimeHelper.NowUnspecified;
                }
            }

            await _s1context.SaveChangesAsync();

            return (true, "Car return updated successfully");
        }
    }
}

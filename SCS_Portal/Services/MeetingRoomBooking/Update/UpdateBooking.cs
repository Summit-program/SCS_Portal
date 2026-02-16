using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.MeetingRoomBooking
{
    public class UpdateBookingRequest
    {
        public int booking_id { get; set; }
        public string booking_title { get; set; } = string.Empty;
        public DateTime booking_from { get; set; }
        public DateTime booking_to { get; set; }
        public string? booking_reason { get; set; }
        public string booking_visitor_group { get; set; } = string.Empty;
        public int booking_participant_number { get; set; }
    }
    public partial class MeetingRoomBookingService
    {
        public async Task<(bool success, string message)> UpdateBookingAsync
            (
                UpdateBookingRequest request,
                string employee_id
            )
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var booking = await _s1context.TrnBooking.FindAsync(request.booking_id);
            if (booking == null)
            {
                return (false, "Booking not found");
            }

            if (string.IsNullOrEmpty(employee_id) || !int.TryParse(employee_id, out int emp_id))
            {
                return (false, "Employee ID not found in session");
            }

            // Parse visitor group enum from string
            if (!Enum.TryParse<booking_visitor_group_type>(request.booking_visitor_group, true, out var visitorGroupEnum))
            {
                return (false, $"Invalid visitor group value: '{request.booking_visitor_group}'");
            }

            // Validate booking_from is not in the past
            if (request.booking_from < DateTime.Now)
            {
                return (false, "Booking cannot be made for past dates or times.");
            }

            if (request.booking_to < DateTime.Now)
            {
                return (false, "Booking cannot be updated. The booking has already ended.");
            }

            // Check for time overlap with pending or approved bookings for the same room (excluding current booking)
            var overlappingBooking = await _s1context.TrnBooking
                 .Where(b => b.meeting_room_id == booking.meeting_room_id)
                 .Where(b => b.booking_id != request.booking_id) // Exclude current booking
                 .Where(b => b.booking_request_status == booking_request_status_type.pending ||
                             b.booking_request_status == booking_request_status_type.approved)
                 .Where(b => b.booking_from < request.booking_to && b.booking_to > request.booking_from)
                 .FirstOrDefaultAsync();

            if (overlappingBooking != null)
            {
                return (false, $"This room is already booked from {overlappingBooking.booking_from.ToString("d MMM, HH:mm yyyy", culture)} to {overlappingBooking.booking_to.ToString("d MMM, HH:mm yyyy", culture)}. Please choose a different time.");
            }

            // Update booking fields
            booking.booking_title = request.booking_title;
            booking.booking_from = request.booking_from;
            booking.booking_to = request.booking_to;
            booking.booking_reason = request.booking_reason;
            booking.booking_visitor_group = visitorGroupEnum;
            booking.booking_participant_number = request.booking_participant_number;

            // Set audit fields
            var modifier = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            booking.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;
            booking.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();

            return (true, "Booking updated successfully");
        }
    }
}

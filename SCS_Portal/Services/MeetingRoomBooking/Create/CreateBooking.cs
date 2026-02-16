using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.MeetingRoomBooking;

namespace SCS_Portal.Services.MeetingRoomBooking
{
    public class CreateBookingRequest
    {
        public string booking_title { get; set; } = string.Empty;
        public DateTime booking_from { get; set; }
        public DateTime booking_to { get; set; }
        public string? booking_reason { get; set; }
        public string booking_visitor_group { get; set; } = string.Empty;
        public int booking_participant_number { get; set; }
        public int meeting_room_id { get; set; }
    }
    public partial class MeetingRoomBookingService
    {
        public async Task<(bool success, string message, EmailData? emailData)> CreateBookingAsync
            (
                CreateBookingRequest request,
                string employee_id,
                string baseUrl
            )
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            // Parse visitor group enum from string
            if (!Enum.TryParse<booking_visitor_group_type>(request.booking_visitor_group, true, out var visitorGroupEnum))
            {
                return (false, $"Invalid visitor group value: '{request.booking_visitor_group}'", null);
            }
            if (string.IsNullOrEmpty(employee_id) || !int.TryParse(employee_id, out int emp_id))
            {
                return (false, "Employee ID not found in session", null);
            }

            // Check for time overlap with pending or approved bookings for the same room
            var overlappingBooking = await _s1context.TrnBooking
                 .Where(b => b.meeting_room_id == request.meeting_room_id)
                 .Where(b => b.booking_request_status == booking_request_status_type.pending ||
                             b.booking_request_status == booking_request_status_type.approved)
                 .Where(b => b.booking_from < request.booking_to && b.booking_to > request.booking_from)
                 .FirstOrDefaultAsync();

            if (overlappingBooking != null)
            {
                return (false, $"This room is already booked from {overlappingBooking.booking_from.ToString("d MMM, HH:mm yyyy", culture)} to {overlappingBooking.booking_to.ToString("d MMM, HH:mm yyyy", culture)}. Please choose a different time.", null);
            }

            if (request.booking_from < DateTime.Now)
            {
                return (false, "Booking cannot be made for past dates or times.", null);
            }

            var model = new TrnBookingModel
            {
                booking_title = request.booking_title,
                booking_from = request.booking_from,
                booking_to = request.booking_to,
                booking_reason = request.booking_reason,
                booking_request_status = booking_request_status_type.pending,
                booking_visitor_group = visitorGroupEnum,
                booking_participant_number = request.booking_participant_number,
                emp_id = emp_id,
                meeting_room_id = request.meeting_room_id,
                booking_approved_by = null,
                booking_approved_on = null
            };

            // Set audit fields
            var creator = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            model.created_by = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id;
            model.created_date = DateTimeHelper.NowUnspecified;
            model.modified_by = null;
            model.modified_date = null;

            _s1context.TrnBooking.Add(model);
            await _s1context.SaveChangesAsync();

            // Send email to all users in email_group when booking is created
            EmailData? emailData = null;
            if (model.booking_request_status == booking_request_status_type.pending)
            {
                try
                {
                    // Get all emails from email_group = EmailGroups.GeneralAdmin
                    var emails = await _s1context.MasAuthorize
                        .Where(a => a.email_group == EmailGroups.GeneralAdmin && a.is_active == true && !string.IsNullOrEmpty(a.email))
                        .Select(a => a.email)
                        .Distinct()
                        .ToListAsync();

                    if (emails.Any())
                    {
                        // Get requester name
                        var requester = await _tigercontext.PNT_Person
                            .FirstOrDefaultAsync(p => p.PersonCode == model.emp_id.ToString());
                        var requesterName = requester != null ? $"{requester.FnameE} {requester.LnameE}" : "User";

                        // Get room info
                        var room = await _s1context.MasMeetingRoom.FirstOrDefaultAsync(m => m.meeting_room_id == model.meeting_room_id);
                        var roomName = room?.meeting_room_name ?? "N/A";
                        var location = room?.meeting_room_location;

                        var approvalUrl = $"{baseUrl}/MeetingRoomBooking/ManageApproval";

                        var subject = "Meeting Room Booking Request";
                        var content = $@"
                                Meeting room booking is <strong style='color:yellow;'>PENDING</strong>.<br><br>
                                <strong>Requester:</strong> {requesterName}<br>
                                <strong>Title:</strong> {model.booking_title}<br>
                                <strong>Room:</strong> {roomName} - {location}<br>
                                <strong>From:</strong> {model.booking_from.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br>
                                <strong>To:</strong> {model.booking_to.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br><br>
                                <table cellspacing='0' cellpadding='0'>
                                    <tr>
                                        <td align='center' bgcolor='#007bff' style='border-radius: 5px;'>
                                            <a href='{approvalUrl}' target='_blank' style='display: inline-block; padding: 12px 24px; font-size: 16px; color: #ffffff; text-decoration: none; border-radius: 5px; font-weight: bold;'>
                                                View Request
                                            </a>
                                        </td>
                                    </tr>
                                </table>
                            ";

                        // First email as TO, rest as CC
                        var toEmail = emails.First();
                        var ccEmails = emails.Skip(1).ToList();
                        var cc = ccEmails.Any() ? string.Join(",", ccEmails) : "";

                        emailData = new EmailData
                        {
                            ToEmail = toEmail!,
                            CcEmails = cc,
                            Subject = subject,
                            Content = content
                        };
                    }
                }
                catch
                {
                    // Booking already saved — just skip email data
                }
            }
            return (true, "Booking created successfully", emailData);
        }
    }
}

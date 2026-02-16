using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.CarBooking
{
    public partial class CarBookingService
    {
        public async Task<(bool success, string message, EmailData? emailData)> UpdateCarBookingStatusAsync(int car_booking_id, string status, string employee_id)
        {
            var booking = await _s1context.TrnCarBooking.FindAsync(car_booking_id);
            if (booking == null)
            {
                return (false, "Booking not found", null);
            }

            if (!Enum.TryParse<booking_request_status_type>(status, out var requestedStatus))
            {
                return (false, "Invalid status value", null);
            }

            if (requestedStatus == booking_request_status_type.canceled && booking.car_booking_from <= DateTime.Now)
            {
                return (false, "Cannot cancel a booking that has already started or passed", null);
            }

            if (string.IsNullOrEmpty(employee_id))
            {
                return (false, "Not logged in", null);
            }

            var currentUser = await _tigercontext.PNT_Person
                .FirstOrDefaultAsync(p => p.PersonCode == employee_id && p.ResignStatus == true);

            if (currentUser == null)
            {
                return (false, "User not found or inactive", null);
            }

            // Check if current user is admin
            var isAdmin = await _s1context.MasAuthorize
                .AnyAsync(a => a.personID == currentUser.PersonID
                       && a.is_active == true
                       && (a.role == AppConstants.Roles.Admin || a.role == AppConstants.Roles.User));

            // Authorization check for approve/reject: must be approver for requester's group (or admin)
            if (requestedStatus == booking_request_status_type.approved || requestedStatus == booking_request_status_type.rejected)
            {
                if (!isAdmin)
                {
                    var requester = await _tigercontext.PNT_Person
                        .FirstOrDefaultAsync(p => p.PersonCode == booking.emp_id.ToString());

                    if (requester == null)
                    {
                        return (false, "Requester not found", null);
                    }

                    var requesterGroupCode = await _tigercontext.PNM_Group
                        .Where(g => g.GroupID == requester.GroupCode)
                        .Select(g => g.GroupCode)
                        .FirstOrDefaultAsync();

                    var isApproverForGroup = await _tigercontext.TAM_ApproveGroup
                        .AnyAsync(g => g.personid1 == currentUser.PersonID && g.groupcode == requesterGroupCode);

                    if (!isApproverForGroup)
                    {
                        return (false, "You are not authorized to approve/reject this booking", null);
                    }
                }
            }

            // Authorization check for cancel: must be owner, approver, or admin
            if (requestedStatus == booking_request_status_type.canceled)
            {
                var isOwner = int.TryParse(employee_id, out int currentEmpId) && booking.emp_id == currentEmpId;

                if (!isOwner && !isAdmin)
                {
                    var requester = await _tigercontext.PNT_Person
                        .FirstOrDefaultAsync(p => p.PersonCode == booking.emp_id.ToString());

                    if (requester == null)
                    {
                        return (false, "Requester not found", null);
                    }

                    var requesterGroupCode = await _tigercontext.PNM_Group
                        .Where(g => g.GroupID == requester.GroupCode)
                        .Select(g => g.GroupCode)
                        .FirstOrDefaultAsync();
                }
            }

            // Get approver's full name
            var approver = await _tigercontext.PNT_Person
                .FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            var approverName = approver != null ? $"{approver.FnameE} {approver.LnameE}" : employee_id;

            booking.car_booking_request_status = requestedStatus;

            if (int.TryParse(employee_id, out int empId))
            {
                booking.car_booking_approved_by = empId;
            }

            // Recalculate mileage_before on approval (may have changed since creation)
            if (requestedStatus == booking_request_status_type.approved)
            {
                var latestReturned = await _s1context.TrnCarBooking
                    .Where(b => b.car_id == booking.car_id
                        && b.car_booking_id != booking.car_booking_id
                        && b.car_mileage_after > 0)
                    .OrderByDescending(b => b.car_mileage_after)
                    .Select(b => b.car_mileage_after)
                    .FirstOrDefaultAsync();

                if (latestReturned > 0)
                {
                    booking.car_mileage_before = latestReturned;
                }
            }

            var now = DateTime.Now;
            booking.car_booking_approved_on = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);
            booking.modified_by = approverName;
            booking.modified_date = DateTime.SpecifyKind(now, DateTimeKind.Unspecified);

            await _s1context.SaveChangesAsync();

            // Build email data for approval notification
            EmailData? emailData = null;
            if (requestedStatus == booking_request_status_type.approved)
            {
                try
                {
                    var emails = await _s1context.MasAuthorize
                        .Where(a => a.email_group == EmailGroups.GeneralAdmin && a.is_active == true && !string.IsNullOrEmpty(a.email))
                        .Select(a => a.email)
                        .Distinct()
                        .ToListAsync();

                    if (emails.Any())
                    {
                        var requesterPerson = await _tigercontext.PNT_Person
                            .FirstOrDefaultAsync(p => p.PersonCode == booking.emp_id.ToString());
                        var requesterName = requesterPerson != null ? $"{requesterPerson.FnameE} {requesterPerson.LnameE}" : "User";

                        var car = await _s1context.MasCar.FirstOrDefaultAsync(c => c.car_id == booking.car_id);
                        var carName = car?.car_license_plate ?? "N/A";

                        var subject = "Car Booking Approved";
                        var content = $@"
                            Car booking request has been <strong style='color:green;'>APPROVED</strong>.<br><br>
                            <strong>Requester:</strong> {requesterName}<br>
                            <strong>Title:</strong> {booking.car_booking_title}<br>
                            <strong>Car:</strong> {carName}<br>
                            <strong>From:</strong> {booking.car_booking_from.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br>
                            <strong>To:</strong> {booking.car_booking_to.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br><br>
                            Please ensure to return the car on time.
                        ";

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
                    // Status already saved — just skip email data
                }
            }

            return (true, $"Booking status updated to {requestedStatus}", emailData);
        }
    }
}

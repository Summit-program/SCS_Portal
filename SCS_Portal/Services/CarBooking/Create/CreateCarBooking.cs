using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.CarBooking
{
    public partial class CarBookingService
    {
        public async Task<(bool success, string message, EmailData? emailData)> CreateCarBookingAsync
            (
                TrnCarBookingModel request,
                string employee_id,
                string baseUrl
            )
        {
            var carInactive = await _s1context.MasCar.FirstOrDefaultAsync(b => b.car_id == request.car_id);

            if (carInactive == null)
            {
                return (false, "Car not found", null);
            }

            if (carInactive.car_isactive == false)
            {
                return (false, "Booking cannot be made for inactive car", null);
            }

            // Check for time conflicts with approved or pending bookings
            var hasConflict = await _s1context.TrnCarBooking.AnyAsync(b =>
                b.car_id == request.car_id &&
                (b.car_booking_request_status == booking_request_status_type.approved ||
                 b.car_booking_request_status == booking_request_status_type.pending) &&
                (
                    // Use actual return date if returned early, otherwise use booked end time
                    request.car_booking_from < (b.car_returned_date ?? b.car_booking_to) &&
                    request.car_booking_to > b.car_booking_from
                )
            );

            if (hasConflict)
            {
                return (false, "This time slot conflicts with an existing booking", null);
            }

            if (request.car_booking_from < DateTime.Now)
            {
                return (false, "Booking cannot be made for past dates or times", null);
            }

            if (string.IsNullOrEmpty(employee_id) || !int.TryParse(employee_id, out int emp_id))
            {
                return (false, "Employee ID not found in session", null);
            }

            var creator = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            var creatorName = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id;

            // Get latest mileage from server, don't trust frontend
            var latestMileage = await _s1context.TrnCarBooking
                .Where(b => b.car_id == request.car_id && b.car_mileage_after > 0)
                .OrderByDescending(b => b.car_mileage_after)
                .Select(b => b.car_mileage_after)
                .FirstOrDefaultAsync();

            // Fall back to car's first mileage if no bookings have been returned yet
            var serverMileageBefore = latestMileage > 0
                ? latestMileage
                : carInactive.car_first_mileage;

            var newBooking = new TrnCarBookingModel
            {
                car_booking_title = request.car_booking_title,
                car_booking_from = request.car_booking_from,
                car_booking_to = request.car_booking_to,
                car_id = request.car_id,
                car_mileage_before = serverMileageBefore,
                car_mileage_after = 0,
                car_booking_reason = request.car_booking_reason,
                emp_id = emp_id,
                car_booking_request_status = booking_request_status_type.pending,
                created_by = creatorName,
                created_date = DateTimeHelper.NowUnspecified,
                modified_by = null,
                modified_date = null
            };

            _s1context.TrnCarBooking.Add(newBooking);
            await _s1context.SaveChangesAsync();

            // Build email data for the controller to send
            EmailData? emailData = null;
            if (newBooking.car_booking_request_status == booking_request_status_type.pending)
            {
                try
                {
                    var requester = await _tigercontext.PNT_Person
                        .FirstOrDefaultAsync(p => p.PersonCode == employee_id);

                    if (requester != null)
                    {
                        var groupName = await _tigercontext.PNM_Group
                            .Where(g => g.GroupID == requester.GroupCode)
                            .Select(g => g.GroupCode)
                            .FirstOrDefaultAsync();

                        var approveGroup = await _tigercontext.TAM_ApproveGroup
                            .FirstOrDefaultAsync(g => g.groupcode == groupName);

                        if (approveGroup?.personid1 != null)
                        {
                            var person1Email = await _tigercontext.PNT_PersonDetail
                              .Where(p => p.PersonID == approveGroup.personid1 && !string.IsNullOrEmpty(p.Email))
                              .Join(_tigercontext.PNT_Person,
                                  pd => pd.PersonID,
                                  p => p.PersonID,
                                  (pd, p) => new { pd.Email, p.ResignStatus, p.ChkDeletePerson })
                              .Where(x => x.ResignStatus == true && x.ChkDeletePerson == true)
                              .Select(x => x.Email)
                              .FirstOrDefaultAsync();

                            if (!string.IsNullOrEmpty(person1Email))
                            {
                                var requesterName = $"{requester.FnameE} {requester.LnameE}";
                                var car = await _s1context.MasCar.FirstOrDefaultAsync(c => c.car_id == request.car_id);
                                var carName = car?.car_license_plate ?? "N/A";
                                var carMake = car?.car_make;
                                var carModel = car?.car_model;

                                var approver = await _tigercontext.PNT_Person
                                     .Join(_tigercontext.PNT_PersonDetail,
                                         person => person.PersonID,
                                         detail => detail.PersonID,
                                         (person, detail) => new { person, detail })
                                     .Where(x => x.detail.Email == person1Email)
                                     .Select(x => new {
                                         Name = x.person.FnameE + " " + x.person.LnameE,
                                     })
                                     .FirstOrDefaultAsync();

                                var approveUrl = $"{baseUrl}/api/car-booking/approve?id={newBooking.car_booking_id}";
                                var rejectUrl = $"{baseUrl}/api/car-booking/reject?id={newBooking.car_booking_id}";

                                var approverName = approver?.Name ?? "Approver";
                                var subject = "Car Booking Request - Pending Your Approval";
                                var content = $@"
                                    A new car booking request requires your approval.<br><br>
                                    <strong>Requester:</strong> {requesterName}<br>
                                    <strong>Title:</strong> {request.car_booking_title}<br>
                                    <strong>Car:</strong> {carName} - {carMake} {carModel}<br>
                                    <strong>From:</strong> {request.car_booking_from.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br>
                                    <strong>To:</strong> {request.car_booking_to.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)}<br>
                                    <strong>Reason:</strong> {request.car_booking_reason ?? "-"}<br><br>
                                    <table cellspacing='0' cellpadding='0'>
                                        <tr>
                                            <td align='center' style='padding-right: 10px;'>
                                                <table cellspacing='0' cellpadding='0'>
                                                    <tr>
                                                        <td align='center' bgcolor='#28a745' style='border-radius: 5px;'>
                                                            <a href='{approveUrl}' target='_blank' style='display: inline-block; padding: 12px 24px; font-size: 16px; color: #ffffff; text-decoration: none; border-radius: 5px; font-weight: bold;'>
                                                                ✓ Approve
                                                            </a>
                                                        </td>
                                                    </tr>
                                                </table>
                                            </td>
                                            <td align='center'>
                                                <table cellspacing='0' cellpadding='0'>
                                                    <tr>
                                                        <td align='center' bgcolor='#dc3545' style='border-radius: 5px;'>
                                                            <a href='{rejectUrl}' target='_blank' style='display: inline-block; padding: 12px 24px; font-size: 16px; color: #ffffff; text-decoration: none; border-radius: 5px; font-weight: bold;'>
                                                                ✗ Reject
                                                            </a>
                                                        </td>
                                                    </tr>
                                                </table>
                                            </td>
                                        </tr>
                                    </table>
                                ";

                                emailData = new EmailData
                                {
                                    title = approverName,
                                    ToEmail = person1Email,
                                    CcEmails = "",
                                    Subject = subject,
                                    Content = content
                                };
                            }
                        }
                    }
                }
                catch
                {
                    // Booking already saved — just skip email data
                }
            }

            return (true, "Car booking created successfully", emailData);
        }
    }
}

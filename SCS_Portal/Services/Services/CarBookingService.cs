using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.Services
{
    public class CarBookingService : ICarBookingService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;

        public CarBookingService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
        }

        // Car
        public async Task<(bool success, string message)> CreateCarAsync(CreateCarRequest request, string employee_id)
        {
            var model = new MasCarModel
            {
                car_license_plate = request.car_license_plate,
                car_make = request.car_make,
                car_model = request.car_model,
                car_year = request.car_year,
                car_vin = request.car_vin,
                car_color = request.car_color,
                car_seat = request.car_seat,
                car_isactive = request.car_isactive,
                car_latest_maintenance = request.car_latest_maintenance,
                car_next_maintenance = request.car_next_maintenance,
                car_next_maintenance_mileage = request.car_next_maintenance_mileage,
                car_first_mileage = request.car_first_mileage
            };

            // Parse transmission enum
            if (Enum.TryParse<car_transmission_type>(request.car_transmission, true, out var transmissionEnum))
            {
                model.car_transmission = transmissionEnum;
            }
            else
            {
                return (false, "Invalid transmission type");
            }

            // Parse fuel type enum
            if (Enum.TryParse<car_fuel_type>(request.car_fuel_type, true, out var fuelTypeEnum))
            {
                model.car_fuel_type = fuelTypeEnum;
            }
            else
            {
                return (false, "Invalid fuel type");
            }

            // Parse category enum
            if (Enum.TryParse<car_category_type>(request.car_category, true, out var categoryEnum))
            {
                model.car_category = categoryEnum;
            }
            else
            {
                return (false, "Invalid category");
            }

            // Create directory if it doesn't exist
            var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "CarImages");
            if (!Directory.Exists(uploadPath))
            {
                Directory.CreateDirectory(uploadPath);
            }

            // Handle all 5 image uploads
            var images = new[] { request.car_image, request.car_image2, request.car_image3, request.car_image4, request.car_image5 };
            var imageProperties = new[] { "car_image", "car_image2", "car_image3", "car_image4", "car_image5" };

            for (int i = 0; i < images.Length; i++)
            {
                var img = images[i];
                if (img != null && img.Length > 0)
                {
                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(img.FileName);
                    var filePath = Path.Combine(uploadPath, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await img.CopyToAsync(stream);
                    }

                    var relativePath = $"Images/CarImages/{fileName}";
                    var property = model.GetType().GetProperty(imageProperties[i]);
                    property?.SetValue(model, relativePath);
                }
            }

            var creator = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            model.created_by = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id;
            model.created_date = DateTimeHelper.NowUnspecified;
            model.modified_by = null;
            model.modified_date = null;

            _s1context.MasCar.Add(model);
            await _s1context.SaveChangesAsync();

            return (true, "Car created successfully");
        }
    
        public async Task<(bool success, string message)> UpdateCarAsync(UpdateCarRequest request, string employee_id)
        {
            var car = await _s1context.MasCar.FindAsync(request.car_id);
            if (car == null)
            {
                return (false, "Car not found");
            }

            // Update basic fields
            car.car_license_plate = request.car_license_plate;
            car.car_make = request.car_make;
            car.car_model = request.car_model;
            car.car_year = request.car_year;
            car.car_vin = request.car_vin;
            car.car_color = request.car_color;
            car.car_seat = request.car_seat;
            car.car_isactive = request.car_isactive;
            car.car_latest_maintenance = request.car_latest_maintenance;
            car.car_next_maintenance = request.car_next_maintenance;
            car.car_next_maintenance_mileage = request.car_next_maintenance_mileage;
            car.car_first_mileage = request.car_first_mileage;

            // Parse category enum
            if (Enum.TryParse<car_category_type>(request.car_category, true, out var categoryEnum))
            {
                car.car_category = categoryEnum;
            }
            else
            {
                return (false, "Invalid category");
            }

            // Parse transmission enum
            if (Enum.TryParse<car_transmission_type>(request.car_transmission, true, out var transmissionEnum))
            {
                car.car_transmission = transmissionEnum;
            }
            else
            {
                return (false, "Invalid transmission type");
            }

            // Parse fuel type enum
            if (Enum.TryParse<car_fuel_type>(request.car_fuel_type, true, out var fuelTypeEnum))
            {
                car.car_fuel_type = fuelTypeEnum;
            }
            else
            {
                return (false, "Invalid fuel type");
            }

            // Create directory if it doesn't exist
            var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "CarImages");
            if (!Directory.Exists(uploadPath))
            {
                Directory.CreateDirectory(uploadPath);
            }

            // Handle all 5 image uploads
            var images = new[] { request.car_image, request.car_image2, request.car_image3, request.car_image4, request.car_image5 };
            var imageProperties = new[] { "car_image", "car_image2", "car_image3", "car_image4", "car_image5" };

            for (int i = 0; i < images.Length; i++)
            {
                var img = images[i];
                if (img != null && img.Length > 0)
                {
                    // Get current image path from model
                    var property = car.GetType().GetProperty(imageProperties[i]);
                    var currentImagePath = property?.GetValue(car) as string;

                    // Delete old image if exists
                    if (!string.IsNullOrEmpty(currentImagePath))
                    {
                        var oldImagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", currentImagePath.TrimStart('/'));
                        if (System.IO.File.Exists(oldImagePath))
                        {
                            System.IO.File.Delete(oldImagePath);
                        }
                    }

                    // Save new image
                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(img.FileName);
                    var filePath = Path.Combine(uploadPath, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await img.CopyToAsync(stream);
                    }

                    var relativePath = $"Images/CarImages/{fileName}";
                    property?.SetValue(car, relativePath);
                }
            }

            // Set audit fields
            var modifier = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            car.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;
            car.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();

            return (true, "Car updated successfully");
        }

        public async Task<bool> DeleteCar (int car_id)
        {
            var car = await _s1context.MasCar.FindAsync(car_id);
            if (car == null)
            {
                return false;
            }

            // Delete all associated images if they exist
            var imageProperties = new[] { "car_image", "car_image2", "car_image3", "car_image4", "car_image5" };

            foreach (var propertyName in imageProperties)
            {
                var property = car.GetType().GetProperty(propertyName);
                var imagePath = property?.GetValue(car) as string;

                if (!string.IsNullOrEmpty(imagePath))
                {
                    var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", imagePath.TrimStart('/'));
                    if (System.IO.File.Exists(fullPath))
                    {
                        System.IO.File.Delete(fullPath);
                    }
                }
            }

            // Delete car from database
            _s1context.MasCar.Remove(car);
            await _s1context.SaveChangesAsync();

            return true;
        }

        // Car Booking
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
                                  (pd, p) => new { pd.Email, p.ResignStatus })
                              .Where(x => x.ResignStatus == true)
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
                           b.car_booking_id != booking.car_booking_id &&
                           b.car_mileage_after == 0)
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

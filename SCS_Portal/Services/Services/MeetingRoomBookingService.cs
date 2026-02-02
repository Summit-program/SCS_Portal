using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.MeetingRoomBooking;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.Services
{
    public class MeetingRoomBookingService : IMeetingRoomBookingService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;

        public MeetingRoomBookingService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
        }

        // Room
        public async Task<(bool success, string message)> CreateRoomAsync(CreateRoomRequest request, string employee_id)
        {
            // Parse location enum
            if (!Enum.TryParse<meeting_room_location_type>(request.meeting_room_location, true, out var locationEnum))
            {
                return (false, $"Invalid location value: '{request.meeting_room_location}'");
            }

            var model = new MasMeetingRoomModel
            {
                meeting_room_name = request.meeting_room_name,
                meeting_room_shortname = request.meeting_room_shortname,
                meeting_room_capacity = request.meeting_room_capacity,
                meeting_room_isactive = request.meeting_room_isactive,
                meeting_room_location = locationEnum
            };

            // Create directory if it doesn't exist
            var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "MeetingRoomImages");
            if (!Directory.Exists(uploadPath))
            {
                Directory.CreateDirectory(uploadPath);
            }

            // Handle all 5 image uploads
            var images = new[] { request.meeting_room_image, request.meeting_room_image2, request.meeting_room_image3,
                         request.meeting_room_image4, request.meeting_room_image5 };
            var imageProperties = new[] { "meeting_room_image", "meeting_room_image2", "meeting_room_image3",
                                  "meeting_room_image4", "meeting_room_image5" };

            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null && images[i].Length > 0)
                {
                    // Generate unique filename
                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(images[i].FileName);
                    var filePath = Path.Combine(uploadPath, fileName);

                    // Save file
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await images[i].CopyToAsync(stream);
                    }

                    // Store relative path in model
                    var relativePath = $"Images/MeetingRoomImages/{fileName}";
                    var property = model.GetType().GetProperty(imageProperties[i]);
                    property?.SetValue(model, relativePath);
                }
            }

            // Set audit fields
            var creator = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            model.created_by = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id;
            model.created_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
            model.modified_by = null;
            model.modified_date = null;

            _s1context.MasMeetingRoom.Add(model);
            await _s1context.SaveChangesAsync();

            return (true, "Room created successfully");
        }
        public async Task<(bool success, string message)> UpdateRoomAsync(UpdateRoomRequest request, string employee_id)
        {
            var room = await _s1context.MasMeetingRoom.FindAsync(request.meeting_room_id);
            if (room == null)
            {
                return (false, "Room not found");
            }

            // Update basic fields
            room.meeting_room_name = request.meeting_room_name;
            room.meeting_room_shortname = request.meeting_room_shortname;
            room.meeting_room_capacity = request.meeting_room_capacity;
            room.meeting_room_isactive = request.meeting_room_isactive;

            // Parse location enum
            if (!Enum.TryParse<meeting_room_location_type>(request.meeting_room_location, true, out var locationEnum))
            {
                return (false, $"Invalid location value: '{request.meeting_room_location}'");
            }
            room.meeting_room_location = locationEnum;

            // Create directory if it doesn't exist
            var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "MeetingRoomImages");
            if (!Directory.Exists(uploadPath))
            {
                Directory.CreateDirectory(uploadPath);
            }

            // Handle all 5 image uploads
            var images = new[] { request.meeting_room_image, request.meeting_room_image2, request.meeting_room_image3,
                        request.meeting_room_image4, request.meeting_room_image5 };
            var imageProperties = new[] { "meeting_room_image", "meeting_room_image2", "meeting_room_image3",
                                  "meeting_room_image4", "meeting_room_image5" };

            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null && images[i].Length > 0)
                {
                    var property = room.GetType().GetProperty(imageProperties[i]);
                    var currentImagePath = property?.GetValue(room) as string;

                    // Delete old image if exists
                    if (!string.IsNullOrEmpty(currentImagePath))
                    {
                        var oldImagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", currentImagePath.TrimStart('/'));
                        if (File.Exists(oldImagePath))
                        {
                            File.Delete(oldImagePath);
                        }
                    }

                    // Generate unique filename
                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(images[i].FileName);
                    var filePath = Path.Combine(uploadPath, fileName);

                    // Save file
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await images[i].CopyToAsync(stream);
                    }

                    // Store relative path in model
                    var relativePath = $"Images/MeetingRoomImages/{fileName}";
                    property?.SetValue(room, relativePath);
                }
            }

            // Set audit fields
            var modifier = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            room.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;
            room.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

            await _s1context.SaveChangesAsync();

            return (true, "Room updated successfully");
        }

        public async Task<bool> DeleteRoomAsync(int meeting_room_id)
        {
            var room = await _s1context.MasMeetingRoom.FindAsync(meeting_room_id);
            if (room == null)
            {
                return false;
            }

            // Delete all associated images
            DeleteRoomImages(room);

            _s1context.MasMeetingRoom.Remove(room);
            await _s1context.SaveChangesAsync();

            return true;
        }

        // Booking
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
                return (false, $"Employee ID not found in session", null);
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
                return (false, $"Booking cannot be made for past dates or times.", null);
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
            model.created_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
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
                    // Get all emails from email_group = 'ga@scseira.com'
                    var emails = await _s1context.MasAuthorize
                        .Where(a => a.email_group == "ga@scseira.com" && a.is_active == true && !string.IsNullOrEmpty(a.email))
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
                catch (Exception emailEx)
                {
                    return(false, $"Failed to send approval email: {emailEx.Message}", null);
                }
            }
            return (true, "Booking created successfully", emailData);
        }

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
                return (false, $"Booking not found");
            }

            if (string.IsNullOrEmpty(employee_id) || !int.TryParse(employee_id, out int emp_id))
            {
                return (false, $"Employee ID not found in session");
            }

            // Parse visitor group enum from string
            if (!Enum.TryParse<booking_visitor_group_type>(request.booking_visitor_group, true, out var visitorGroupEnum))
            {
                return (false, $"Invalid visitor group value: '{request.booking_visitor_group}'");
            }

            // Validate booking_from is not in the past
            if (request.booking_from < DateTime.Now)
            {
                return (false, $"Booking cannot be made for past dates or times.");
            }

            if (request.booking_to < DateTime.Now)
            {
                return (false, $"Booking cannot be updated. The booking has already ended.");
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
            booking.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

            await _s1context.SaveChangesAsync();

            return (true, "Booking updated successfully");
        }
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
        
        // Equipment
        public async Task<(bool success, string message)> CreateEquipmentAsync(CreateEquipmentRequest request, string employee_id)
        {
            var model = new MasEquipmentModel
            {
                meeting_room_id = request.meeting_room_id,
                equipment_name = request.equipment_name,
                quantity = request.quantity,
                remark = request.remark
            };

            if (request.equipment_image != null && request.equipment_image.Length > 0)
            {
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "EquipmentImages");
                if (!Directory.Exists(uploadPath))
                {
                    Directory.CreateDirectory(uploadPath);
                }

                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(request.equipment_image.FileName);
                var filePath = Path.Combine(uploadPath, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await request.equipment_image.CopyToAsync(stream);
                }

                model.equipment_image = $"Images/EquipmentImages/{fileName}";
            }

            var creator = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            model.created_by = creator != null ? $"{creator.FnameE} {creator.LnameE}" : employee_id;
            model.created_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

            _s1context.MasEquipment.Add(model);
            await _s1context.SaveChangesAsync();

            return (true, "Equipment created successfully");
        }

        public async Task<(bool success, string message)> UpdateEquipmentAsync(UpdateEquipmentRequest request, string employee_id)
        {
            var equipment = await _s1context.MasEquipment.FindAsync(request.equipment_id);
            if (equipment == null)
            {
                return (false, "Equipment not found");
            }

            // Update fields
            equipment.meeting_room_id = request.meeting_room_id;
            equipment.equipment_name = request.equipment_name;
            equipment.quantity = request.quantity;
            equipment.remark = request.remark;

            // Handle image upload if new image provided
            if (request.equipment_image != null && request.equipment_image.Length > 0)
            {
                // Delete old image if exists
                if (!string.IsNullOrEmpty(equipment.equipment_image))
                {
                    var oldImagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", equipment.equipment_image.TrimStart('/'));
                    if (File.Exists(oldImagePath))
                    {
                        File.Delete(oldImagePath);
                    }
                }

                // Create directory if it doesn't exist
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "EquipmentImages");
                if (!Directory.Exists(uploadPath))
                {
                    Directory.CreateDirectory(uploadPath);
                }

                // Generate unique filename
                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(request.equipment_image.FileName);
                var filePath = Path.Combine(uploadPath, fileName);

                // Save file
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await request.equipment_image.CopyToAsync(stream);
                }

                // Store relative path in model
                equipment.equipment_image = $"Images/EquipmentImages/{fileName}";
            }

            // Set audit fields
            var modifier = await _tigercontext.PNT_Person.FirstOrDefaultAsync(p => p.PersonCode == employee_id);
            equipment.modified_by = modifier != null ? $"{modifier.FnameE} {modifier.LnameE}" : employee_id;
            equipment.modified_date = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

            await _s1context.SaveChangesAsync();

            return (true, "Equipment updated successfully");
        }

        public async Task<bool> DeleteEquipment(int equipment_id)
        {
            var equipment = await _s1context.MasEquipment.FindAsync(equipment_id);
            if (equipment == null)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(equipment.equipment_image))
            {
                var imagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", equipment.equipment_image.TrimStart('/'));
                if (File.Exists(imagePath))
                {
                    File.Delete(imagePath);
                }
            }

            _s1context.MasEquipment.Remove(equipment);
            await _s1context.SaveChangesAsync();

            return true;
        }

        private void DeleteRoomImages(MasMeetingRoomModel room)
        {
            var imageProperties = new[] {
            "meeting_room_image", "meeting_room_image2", "meeting_room_image3",
            "meeting_room_image4", "meeting_room_image5"
        };

            foreach (var propertyName in imageProperties)
            {
                var property = room.GetType().GetProperty(propertyName);
                var imagePath = property?.GetValue(room) as string;

                if (!string.IsNullOrEmpty(imagePath))
                {
                    var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", imagePath.TrimStart('/'));
                    if (File.Exists(fullPath))
                    {
                        File.Delete(fullPath);
                    }
                }
            }
        }
    }
}

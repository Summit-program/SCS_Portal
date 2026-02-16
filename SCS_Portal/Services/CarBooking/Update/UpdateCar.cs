using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.CarBooking
{
    public class UpdateCarRequest
    {
        public int car_id { get; set; }
        public string car_license_plate { get; set; } = string.Empty;
        public string car_category { get; set; } = string.Empty;
        public string car_make { get; set; } = string.Empty;
        public string car_model { get; set; } = string.Empty;
        public int? car_year { get; set; }
        public string? car_vin { get; set; }
        public string? car_color { get; set; }
        public int? car_seat { get; set; }
        public string car_transmission { get; set; } = string.Empty;
        public string car_fuel_type { get; set; } = string.Empty;
        public bool car_isactive { get; set; }
        public DateOnly? car_latest_maintenance { get; set; }
        public DateOnly? car_next_maintenance { get; set; }
        public int? car_next_maintenance_mileage { get; set; }
        public int car_first_mileage { get; set; }
        public IFormFile car_image { get; set; } = null!;
        public IFormFile? car_image2 { get; set; }
        public IFormFile? car_image3 { get; set; }
        public IFormFile? car_image4 { get; set; }
        public IFormFile? car_image5 { get; set; }
    }
    public partial class CarBookingService
    {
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
    }
}

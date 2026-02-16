using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.CarBooking
{
    public class CreateCarRequest
    {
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
    }
}

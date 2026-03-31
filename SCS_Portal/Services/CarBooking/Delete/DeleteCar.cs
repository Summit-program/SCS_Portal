namespace SCS_Portal.Services.CarBooking
{
    public partial class CarBookingService
    {
        public async Task<bool> DeleteCar(int car_id)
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
                    var fullPath = Path.Combine(@"D:\S1_Images", imagePath.TrimStart('/').Substring("Images/".Length));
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
    }
}

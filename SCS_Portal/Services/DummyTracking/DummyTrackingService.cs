using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService : IDummyTrackingService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;

        public DummyTrackingService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
        }

        private async Task<string?> SavePhotoAsync(IFormFile photo)
        {
            if (photo == null || photo.Length == 0) return null;

            var uploadPath = Path.Combine(@"D:\S1_Images", "DummyImages");
            if (!Directory.Exists(uploadPath)) Directory.CreateDirectory(uploadPath);

            var fileName = Guid.NewGuid().ToString() + ".webp";
            var filePath = Path.Combine(uploadPath, fileName);

            using var image = await Image.LoadAsync(photo.OpenReadStream());

            if (image.Width > 1280 || image.Height > 1280)
                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Size = new Size(1280, 1280),
                    Mode = ResizeMode.Max
                }));

            image.Mutate(x => x.AutoOrient());

            await image.SaveAsWebpAsync(filePath, new WebpEncoder { Quality = 75 });

            return $"Images/DummyImages/{fileName}";
        }

        private async Task<string> GetEmployeeNameAsync(string employeeId)
        {
            var person = await _tigercontext.PNT_Person
                .Where(p => p.PersonCode == employeeId)
                .Select(p => new { p.FnameE, p.LnameE })
                .FirstOrDefaultAsync();
            return person != null ? $"{person.FnameE} {person.LnameE}".Trim() : employeeId;
        }
    }
}

using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.ScrapRecorder;
using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Formats.Webp;

namespace SCS_Portal.Services.ScrapRecorder
{
    public partial class ScrapRecorderService : IScrapRecorderService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;

        public ScrapRecorderService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
        }

        private async Task<string> GetEmployeeNameAsync(string employee_id)
        {
            var person = await _tigercontext.PNT_Person
                .Where(p => p.PersonCode == employee_id)
                .Select(p => new { p.FnameE, p.LnameE })
                .FirstOrDefaultAsync();
            return person != null ? $"{person.FnameE} {person.LnameE}".Trim() : employee_id;
        }

        private async Task<string> SavePhotoAsync(IFormFile photo)
        {
            var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Images", "ScrapImages");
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

            return $"Images/ScrapImages/{fileName}";
        }    
    }
}

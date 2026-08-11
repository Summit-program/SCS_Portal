using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace SCS_Portal.Services.PMCheckSheet
{
    public partial class PMCheckSheetService : IPMCheckSheetService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;
        private readonly IEmployeeLookupService _employeeLookup;

        public PMCheckSheetService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext, IEmployeeLookupService employeeLookup)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
            _employeeLookup = employeeLookup;
        }

        private async Task<string> SaveInspectionPhotoAsync(IFormFile photo, string dept, DateTime checkSheetDate)
        {
            var uploadPath = Path.Combine(@"D:\S1_Images", "PMCheckSheetImages", "Inspection", dept, checkSheetDate.ToString("yyyyMMdd"));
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

            return $"Images/PMCheckSheetImages/Inspection/{dept}/{checkSheetDate:yyyyMMdd}/{fileName}";
        }

        // Example (reference) images uploaded from the Manage Check Items page. Same webp
        // compression as inspection photos, but stored under Example/<dept> with no date folder
        // since master images are replaced in place, not accumulated per day.
        private async Task<string> SaveExampleImageAsync(IFormFile photo, string dept)
        {
            var uploadPath = Path.Combine(@"D:\S1_Images", "PMCheckSheetImages", "Example", dept);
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

            return $"Images/PMCheckSheetImages/Example/{dept}/{fileName}";
        }

        // MasCheckItemImage holds two path formats (same two the views' imgUrl() JS normalizer
        // handles): app-saved paths are "Images/..." with forward slashes; the seeded reference
        // rows are "PMCheckSheetImages\Reference\..." with backslashes and no prefix. Both are
        // relative to the D:\S1_Images mount once the optional "Images/" prefix is stripped.
        private static string ResolveImageDiskPath(string relativePath)
        {
            var p = relativePath.Replace('\\', '/').TrimStart('/');
            if (p.StartsWith("Images/", StringComparison.OrdinalIgnoreCase))
                p = p.Substring("Images/".Length);
            return Path.Combine(@"D:\S1_Images", p.Replace('/', Path.DirectorySeparatorChar));
        }

        private void DeleteInspectionPhoto(string? relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return;
            var disk = ResolveImageDiskPath(relativePath);
            if (File.Exists(disk)) File.Delete(disk);
        }
    }
}

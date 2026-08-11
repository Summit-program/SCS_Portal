using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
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

        // Reads one upload into memory. MUST be called sequentially — IFormFile streams share the single request
        // body buffer and are NOT safe to read concurrently. Once in a byte[], the heavy work can run in parallel.
        private static async Task<byte[]?> ReadUploadAsync(IFormFile? photo)
        {
            if (photo == null || photo.Length == 0) return null;
            using var ms = new MemoryStream();
            await photo.CopyToAsync(ms);
            return ms.ToArray();
        }

        private async Task<string?> SavePhotoAsync(byte[]? photoBytes)
        {
            if (photoBytes == null || photoBytes.Length == 0) return null;

            var uploadPath = Path.Combine(@"D:\S1_Images", "DummyImages");
            if (!Directory.Exists(uploadPath)) Directory.CreateDirectory(uploadPath);

            var fileName = Guid.NewGuid().ToString() + ".webp";
            var filePath = Path.Combine(uploadPath, fileName);

            // Decode the (large) phone photo straight to a reduced size — for JPEGs ImageSharp uses fast DCT
            // down-scaling, so a 12MP photo isn't fully decoded just to be shrunk to 1280px. Big win for phone photos.
            var decoderOptions = new DecoderOptions { TargetSize = new Size(1280, 1280) };
            using var ms = new MemoryStream(photoBytes);
            using var image = await Image.LoadAsync(decoderOptions, ms);

            if (image.Width > 1280 || image.Height > 1280)
                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Size = new Size(1280, 1280),
                    Mode = ResizeMode.Max
                }));

            image.Mutate(x => x.AutoOrient());

            await image.SaveAsWebpAsync(filePath, new WebpEncoder
            {
                Quality = 75,
                Method = WebpEncodingMethod.Fastest   // far faster encode; same resolution/quality, file just slightly larger
            });

            return $"Images/DummyImages/{fileName}";
        }

        // Remove a stored photo from disk. The DB keeps the web path ("Images/DummyImages/{guid}.webp");
        // strip the "Images/" prefix and rebase on D:\S1_Images to get the real file. Mirrors ScrapRecorder's
        // DeleteScrapImage so the upload folder doesn't accumulate orphaned files on edit/delete.
        private void DeleteDummyImage(string? relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return;
            var disk = Path.Combine(@"D:\S1_Images", relativePath.TrimStart('/').Substring("Images/".Length));
            if (File.Exists(disk)) File.Delete(disk);
        }

        // Photo policy: every camera the machine actually has must be photographed before a record can be saved.
        // Active cameras minus this machine's exclusions → the image slots (1-6) that are mandatory. A machine
        // with no cameras left requires none. Mirrors DummyRecord.cshtml's client-side check.
        private async Task<List<(int slot, string name)>> GetRequiredCameraSlotsAsync(int workCenterId)
        {
            var excluded = await _s1context.MasDummyCameraExclude.AsNoTracking()
                .Where(e => e.map_work_center_id == workCenterId)
                .Select(e => e.dummy_camera_id)
                .ToListAsync();

            var cameras = await _s1context.MasDummyCamera.AsNoTracking()
                .Where(c => c.dummy_camera_isactive && !excluded.Contains(c.dummy_camera_id))
                .OrderBy(c => c.dummy_camera_sort_order ?? c.dummy_camera_image_slot)
                .Select(c => new { c.dummy_camera_image_slot, c.dummy_camera_name })
                .ToListAsync();

            return cameras
                .Select(c => (slot: c.dummy_camera_image_slot, name: c.dummy_camera_name))
                .ToList();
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

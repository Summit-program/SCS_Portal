using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.ScrapRecorder;
using Microsoft.EntityFrameworkCore;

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
            if (!Directory.Exists(uploadPath))
            {
                Directory.CreateDirectory(uploadPath);
            }

            var fileName = Guid.NewGuid().ToString() + Path.GetExtension(photo.FileName);
            var filePath = Path.Combine(uploadPath, fileName);
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await photo.CopyToAsync(stream);
            }
            return $"Images/ScrapImages/{fileName}";
        }   
    }
}

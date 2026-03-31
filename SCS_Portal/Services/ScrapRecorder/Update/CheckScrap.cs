using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.ScrapRecorder
{
    public partial class ScrapRecorderService
    {
        public async Task<(bool success, string message)> CheckScrapAsync(int scrap_id, IFormFile? checker_photo, string employee_id)
        {
            var scrap = await _s1context.TrnScrap.FindAsync(scrap_id);
            if (scrap == null) return (false, "ไม่พบข้อมูล");

            if (checker_photo != null && checker_photo.Length > 0)
            {
                DeleteScrapImage(scrap.scrap_image_checker);
                scrap.scrap_image_checker = await SavePhotoAsync(checker_photo);
            }
            var employeeName = await GetEmployeeNameAsync(employee_id);

            scrap.scrap_status = scrap_status.approved;
            scrap.scrap_emp_id_checker = employee_id;
            scrap.modified_by = employeeName;
            scrap.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "บันทึกการตรวจสอบสำเร็จ");
        }
    }
}

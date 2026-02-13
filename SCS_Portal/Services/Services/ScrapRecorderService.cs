using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.ScrapRecorder;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.Services
{
    public class ScrapRecorderService : IScrapRecorderService
    {
        private readonly S1DigitalizeDBContext _s1context;

        public ScrapRecorderService(S1DigitalizeDBContext s1context)
        {
            _s1context = s1context;
        }

        public async Task<(bool success, string message)> CreateScrapAsync(CreateScrapRequest request, string employee_id)
        {
            // Calculate weights
            decimal scrapWeight = request.total_weight - (request.tare_weight ?? 0) - (request.tray_weight ?? 0);
            decimal? ngQuantity = request.ng_weight > 0 ? Math.Floor((scrapWeight * 1000) / request.ng_weight) : 0;

            // Save image
            string? imagePath = null;
            if (request.photo != null && request.photo.Length > 0)
            {
                imagePath = await SavePhotoAsync(request.photo);
            }

            var scrap = new TrnScrapModel
            {
                map_work_center_id = request.machine,
                scrap_date = DateTimeHelper.ToUnspecified(request.scrap_date),
                scrap_status = scrap_status.pending,
                scrap_part = request.part_name,
                scrap_lot = request.lot_number,
                scrap_woc = request.woc,
                scrap_category = request.scenario == "scrap" ? scrap_category.Scrap : scrap_category.NG,
                scrap_total_weight = request.total_weight,
                scrap_tare_weight = request.tare_weight,
                scrap_tray_weight = request.tray_weight,
                scrap_weight = scrapWeight,
                scrap_ng_weight = request.ng_weight,
                scrap_ng_quantity = ngQuantity,
                scrap_reason = request.reason,
                scrap_container_id = request.container_id,
                scrap_remark = request.remark,
                scrap_emp_id = employee_id,
                scrap_image_entry = imagePath,
                scrap_emp_id_checker = request.approver,
                created_by = employee_id,
                created_date = DateTimeHelper.NowUnspecified
            };

            _s1context.TrnScrap.Add(scrap);
            await _s1context.SaveChangesAsync();

            return (true, "บันทึกข้อมูลสำเร็จ");
        }

        public async Task<(bool success, string message)> UpdateScrapAsync(UpdateScrapRequest request, string employee_id)
        {
            var scrap = await _s1context.TrnScrap.FindAsync(request.scrap_id);
            if (scrap == null) return (false, "ไม่พบข้อมูล");

            // Calculate weights
            decimal scrapWeight = request.total_weight - (request.tare_weight ?? 0) - (request.tray_weight ?? 0);
            decimal? ngQuantity = request.ng_weight > 0 ? Math.Floor((scrapWeight * 1000) / request.ng_weight) : 0;

            // Save new entry photo if provided
            if (request.photo != null && request.photo.Length > 0)
            {
                scrap.scrap_image_entry = await SavePhotoAsync(request.photo);
            }

            // Save checker photo if provided
            if (request.checker_photo != null && request.checker_photo.Length > 0)
            {
                scrap.scrap_image_checker = await SavePhotoAsync(request.checker_photo);
            }

            scrap.scrap_date = DateTimeHelper.ToUnspecified(request.scrap_date);
            scrap.scrap_category = request.scenario == "scrap" ? scrap_category.Scrap : scrap_category.NG;
            scrap.map_work_center_id = request.machine;
            scrap.scrap_part = request.part_name;
            scrap.scrap_lot = request.lot_number;
            scrap.scrap_woc = request.woc;
            scrap.scrap_total_weight = request.total_weight;
            scrap.scrap_tare_weight = request.tare_weight;
            scrap.scrap_tray_weight = request.tray_weight;
            scrap.scrap_weight = scrapWeight;
            scrap.scrap_ng_weight = request.ng_weight;
            scrap.scrap_ng_quantity = ngQuantity;
            scrap.scrap_reason = request.reason;
            scrap.scrap_container_id = request.container_id;
            scrap.scrap_remark = request.remark;
            scrap.scrap_emp_id_checker = request.approver;
            scrap.modified_by = employee_id;
            scrap.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "อัปเดตข้อมูลสำเร็จ");
        }

        public async Task<(bool success, string message)> CheckScrapAsync(int scrap_id, IFormFile? checker_photo, string employee_id)
        {
            var scrap = await _s1context.TrnScrap.FindAsync(scrap_id);
            if (scrap == null) return (false, "ไม่พบข้อมูล");

            if (checker_photo != null && checker_photo.Length > 0)
            {
                scrap.scrap_image_checker = await SavePhotoAsync(checker_photo);
            }
            scrap.scrap_status = scrap_status.approved;
            scrap.scrap_emp_id_checker = employee_id;
            scrap.modified_by = employee_id;
            scrap.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "บันทึกการตรวจสอบสำเร็จ");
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

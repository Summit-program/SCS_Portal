using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.ScrapRecorder;
using SCS_Portal.Services.ServiceInterfaces;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.Services
{
    public class ScrapRecorderService : IScrapRecorderService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;

        public ScrapRecorderService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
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
                scrap_category = Enum.Parse<scrap_category>(request.scenario),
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
            scrap.scrap_category = Enum.Parse<scrap_category>(request.scenario);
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

        public ScrapDetailResponse? GetScrapById(int id)
        {
            var scrap = _s1context.TrnScrap
                .Where(s => s.scrap_id == id)
                .Select(s => new
                {
                    s.scrap_id,
                    s.scrap_date,
                    s.scrap_category,
                    s.map_work_center_id,
                    s.scrap_part,
                    s.scrap_lot,
                    s.scrap_woc,
                    s.scrap_total_weight,
                    s.scrap_tare_weight,
                    s.scrap_tray_weight,
                    s.scrap_weight,
                    s.scrap_ng_weight,
                    s.scrap_ng_quantity,
                    s.scrap_reason,
                    s.scrap_container_id,
                    s.scrap_remark,
                    s.scrap_image_entry,
                    s.scrap_emp_id,
                    dept = _s1context.MasMapWorkCenter
                        .Where(m => m.map_work_center_id == s.map_work_center_id)
                        .Select(m => m.map_work_center_dept)
                        .FirstOrDefault(),
                    machine = _s1context.MasMapWorkCenter
                        .Where(m => m.map_work_center_id == s.map_work_center_id)
                        .Select(m => m.map_work_center_machine)
                        .FirstOrDefault()
                })
                .FirstOrDefault();

            if (scrap == null) return null;

            var recorderName = _tigercontext.PNT_Person
                .Where(p => p.PersonCode == scrap.scrap_emp_id)
                .Select(p => (p.FnameE + " " + p.LnameE).Trim())
                .FirstOrDefault() ?? scrap.scrap_emp_id;

            return new ScrapDetailResponse
            {
                scrap_id = scrap.scrap_id,
                scrap_date = scrap.scrap_date,
                scrap_category = scrap.scrap_category.ToString(),
                map_work_center_id = scrap.map_work_center_id,
                scrap_part = scrap.scrap_part,
                scrap_lot = scrap.scrap_lot,
                scrap_woc = scrap.scrap_woc,
                scrap_total_weight = scrap.scrap_total_weight,
                scrap_tare_weight = scrap.scrap_tare_weight,
                scrap_tray_weight = scrap.scrap_tray_weight,
                scrap_weight = scrap.scrap_weight,
                scrap_ng_weight = scrap.scrap_ng_weight,
                scrap_ng_quantity = scrap.scrap_ng_quantity,
                scrap_reason = scrap.scrap_reason,
                scrap_container_id = scrap.scrap_container_id,
                scrap_remark = scrap.scrap_remark,
                scrap_image_entry = scrap.scrap_image_entry,
                scrap_emp_id = scrap.scrap_emp_id,
                dept = scrap.dept.ToString(),
                machine = scrap.machine,
                recorder_name = recorderName
            };
        }

        public async Task<(bool success, string message)> CreateMachineAsync(string machine, string dept, string employee_id)
        {
            var entry = new MasMapWorkCenterModel
            {
                map_work_center_machine = machine,
                map_work_center_dept = Enum.Parse<scrap_dept>(dept),
                created_by = employee_id,
                created_date = DateTimeHelper.NowUnspecified
            };

            _s1context.MasMapWorkCenter.Add(entry);
            await _s1context.SaveChangesAsync();
            return (true, "เพิ่มข้อมูลสำเร็จ");
        }

        public async Task<(bool success, string message)> UpdateMachineAsync(int id, string machine, string dept, string employee_id)
        {
            var entry = await _s1context.MasMapWorkCenter.FindAsync(id);
            if (entry == null) return (false, "ไม่พบข้อมูล");

            entry.map_work_center_machine = machine;
            entry.map_work_center_dept = Enum.Parse<scrap_dept>(dept);
            entry.modified_by = employee_id;
            entry.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "อัปเดตข้อมูลสำเร็จ");
        }

        public async Task<(bool success, string message)> DeleteMachineAsync(int id)
        {
            var entry = await _s1context.MasMapWorkCenter.FindAsync(id);
            if (entry == null) return (false, "ไม่พบข้อมูล");

            _s1context.MasMapWorkCenter.Remove(entry);
            await _s1context.SaveChangesAsync();
            return (true, "ลบข้อมูลสำเร็จ");
        }

        public async Task<(bool success, string message)> CreateScrapReasonAsync(string name, string dept, string category, string employee_id)
        {
            var entry = new MasScrapReasonModel
            {
                scrap_reason_name = name,
                scrap_reason_dept = Enum.Parse<scrap_dept>(dept),
                scrap_reason_category = Enum.Parse<scrap_category>(category),
                created_by = employee_id,
                created_date = DateTimeHelper.NowUnspecified
            };

            _s1context.MasScrapReason.Add(entry);
            await _s1context.SaveChangesAsync();
            return (true, "เพิ่มข้อมูลสำเร็จ");
        }

        public async Task<(bool success, string message)> UpdateScrapReasonAsync(int id, string name, string dept, string category, string employee_id)
        {
            var entry = await _s1context.MasScrapReason.FindAsync(id);
            if (entry == null) return (false, "ไม่พบข้อมูล");

            entry.scrap_reason_name = name;
            entry.scrap_reason_dept = Enum.Parse<scrap_dept>(dept);
            entry.scrap_reason_category = Enum.Parse<scrap_category>(category);
            entry.modified_by = employee_id;
            entry.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "อัปเดตข้อมูลสำเร็จ");
        }

        public async Task<(bool success, string message)> DeleteScrapReasonAsync(int id)
        {
            var entry = await _s1context.MasScrapReason.FindAsync(id);
            if (entry == null) return (false, "ไม่พบข้อมูล");

            _s1context.MasScrapReason.Remove(entry);
            await _s1context.SaveChangesAsync();
            return (true, "ลบข้อมูลสำเร็จ");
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
        public async Task<(bool success, string message, ScrapPrintModel? data)> GetScrapForPrintAsync(int scrapId)
        {
            try
            {
                var scrap = await _s1context.TrnScrap
                    .Where(s => s.scrap_id == scrapId)
                    .Select(s => new
                    {
                        s.scrap_id,
                        s.scrap_date,
                        s.map_work_center_id,
                        s.scrap_part,
                        s.scrap_lot,
                        s.scrap_woc,
                        s.scrap_weight,
                        s.scrap_ng_quantity,
                        s.scrap_reason,
                        s.scrap_remark,
                        s.scrap_emp_id,
                        s.scrap_emp_id_checker
                    })
                    .FirstOrDefaultAsync();

                if (scrap == null)
                    return (false, "ไม่พบข้อมูล", null);

                var workCenter = await _s1context.MasMapWorkCenter
                    .Where(w => w.map_work_center_id == scrap.map_work_center_id)
                    .Select(w => new { w.map_work_center_dept, w.map_work_center_machine })
                    .FirstOrDefaultAsync();

                string recordedBy = string.Empty;
                if (!string.IsNullOrEmpty(scrap.scrap_emp_id))
                {
                    var recorder = await _tigercontext.PNT_Person
                        .Where(p => p.PersonCode == scrap.scrap_emp_id)
                        .Select(p => new { p.FnameE, p.LnameE })
                        .FirstOrDefaultAsync();
                    if (recorder != null)
                        recordedBy = $"{recorder.FnameE} {recorder.LnameE}".Trim();
                }

                string approvedBy = string.Empty;
                if (!string.IsNullOrEmpty(scrap.scrap_emp_id_checker))
                {
                    var approver = await _tigercontext.PNT_Person
                        .Where(p => p.PersonCode == scrap.scrap_emp_id_checker)
                        .Select(p => new { p.FnameE, p.LnameE })
                        .FirstOrDefaultAsync();
                    if (approver != null)
                        approvedBy = $"{approver.FnameE} {approver.LnameE}".Trim();
                }

                var printModel = new ScrapPrintModel
                {
                    ScrapId = scrap.scrap_id,
                    ScrapNo = $"NG-{scrap.scrap_id:D6}",
                    ScrapDate = scrap.scrap_date,
                    Department = workCenter?.map_work_center_dept.ToString() ?? "-",
                    Machine = workCenter?.map_work_center_machine ?? "-",
                    PartName = scrap.scrap_part,
                    Lot = scrap.scrap_lot,
                    WOC = scrap.scrap_woc ?? "-",
                    ScrapNGWeight = scrap.scrap_weight,
                    NGQuantity = scrap.scrap_ng_quantity,
                    Reason = scrap.scrap_reason,
                    Remark = scrap.scrap_remark ?? "-",
                    RecordedBy = recordedBy,
                    ApprovedBy = approvedBy
                };

                return (true, "ดึงข้อมูลสำเร็จ", printModel);
            }
            catch (Exception ex)
            {
                return (false, $"เกิดข้อผิดพลาด: {ex.Message}", null);
            }
        }

        public async Task<(bool success, string message)> UpdateScrapPrintStatusAsync(int scrapId, string employee_id)
        {
            try
            {
                var scrap = await _s1context.TrnScrap.FindAsync(scrapId);
                if (scrap == null)
                    return (false, "ไม่พบข้อมูล");

                scrap.scrap_print = true;
                scrap.modified_by = employee_id;
                scrap.modified_date = DateTime.Now;
                await _s1context.SaveChangesAsync();

                return (true, "อัพเดทสถานะสำเร็จ");
            }
            catch (Exception ex)
            {
                return (false, $"เกิดข้อผิดพลาด: {ex.Message}");
            }
        }
    }
}

using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Services.ScrapRecorder
{
    public partial class ScrapRecorderService
    {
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
    }
}

using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.PMCheckSheet
{
    public partial class PMCheckSheetService
    {
        // Permission gate ("PMCheckSheet.Approve" — SystemAdmin + PMCheckSheetChecker role 6) is
        // enforced in PMCheckSheetController.ApproveCheckSheet, mirroring DummyTracking.
        public async Task<(bool success, string message)> ApproveCheckSheetAsync(int checkSheetId, bool approved, string employeeId)
        {
            var checkSheet = await _s1context.TrnCheckSheet.FirstOrDefaultAsync(t => t.check_sheet_id == checkSheetId);
            if (checkSheet == null) return (false, "ไม่พบข้อมูล");

            if (checkSheet.check_sheet_status != "pending")
                return (false, "รายการนี้ถูกตรวจไปแล้ว");

            // A checker may not approve/reject a sheet they submitted themselves — even if they
            // are a Leader/Supervisor/Manager. Someone else must check it. (Same rule as Dummy.)
            if (checkSheet.check_sheet_inspector_id == employeeId)
                return (false, "You cannot approve a check sheet that you submitted yourself.");

            var employeeName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

            checkSheet.check_sheet_status = approved ? "approved" : "rejected";
            checkSheet.check_sheet_approved_by = employeeId;
            checkSheet.check_sheet_approved_on = DateTimeHelper.NowUnspecified;
            checkSheet.modified_by = employeeName;
            checkSheet.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, approved ? "อนุมัติสำเร็จ" : "Reject สำเร็จ");
        }
    }
}

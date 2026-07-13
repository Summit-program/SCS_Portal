using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        // ยังพึ่ง ApplicationDBContext ตรงๆ เพราะต้องการ deptCode/deptName ของคนคนเดียว
        // (join PNT_Person กับ PNM_Dept ตาม PersonCode) ซึ่ง IEmployeeLookupService
        // ยังไม่รองรับ — เป็น known deviation จาก STD ที่ตั้งใจ defer ไว้ก่อน
        // (จุดที่ 4 ของ field _tigercontext ที่ใช้ร่วมกันใน BudgetControlService —
        // ดู comment เต็มที่ประกาศ field ใน ManageAccountCodes.cs)
        public async Task<(string? DeptCode, string? DeptName)> GetPersonDeptCodeAsync(string employeeId)
        {
            var person = await _tigercontext.PNT_Person
                .Where(p => p.PersonCode == employeeId && p.ResignStatus == true && p.ChkDeletePerson == true)
                .Join(_tigercontext.PNM_Dept,
                    emp => emp.deptID,
                    dept => dept.deptID,
                    (emp, dept) => new { dept.deptCode, dept.deptName })
                .FirstOrDefaultAsync();

            return (person?.deptCode, person?.deptName);
        }

        public async Task<bool> IsAccountingUserAsync(string employeeId)
        {
            var (deptCode, deptName) = await GetPersonDeptCodeAsync(employeeId);
            return (deptCode != null && deptCode.EndsWith("AF", StringComparison.OrdinalIgnoreCase)) || deptName == "บัญชีและการเงิน";
        }

        public async Task<bool> IsHrUserAsync(string employeeId)
        {
            var (deptCode, _) = await GetPersonDeptCodeAsync(employeeId);
            return deptCode != null && deptCode.Contains("HR");
        }
    }
}

using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.BudgetControl.Gl
{
    public partial class GlService
    {
        public async Task<(bool success, string message)> UpdateGlDeptMappingAsync(int id, string accountCode, string deptCmb2Code, bool isActive, string employeeId)
        {
            try
            {
                if (!IsValidAccountCode(accountCode))
                    return (false, InvalidAccountCodeMessage);

                if (!IsValidDeptCode(deptCmb2Code))
                    return (false, DeptRequiredMessage);

                var mapping = await _s1context.MasMapGlDept
                    .FirstOrDefaultAsync(m => m.map_gl_dept_id == id);

                if (mapping == null)
                    return (false, "Mapping not found.");

                // Validate duplicate (if changed)
                if (mapping.account_code != accountCode || mapping.dept_cmb2code != deptCmb2Code)
                {
                    var exists = await _s1context.MasMapGlDept
                        .AnyAsync(m => m.map_gl_dept_id != id && m.account_code == accountCode && m.dept_cmb2code == deptCmb2Code);

                    if (exists)
                        return (false, $"Mapping already exists for Account Code {accountCode} and Department {deptCmb2Code}.");
                }

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                mapping.account_code = accountCode.Trim();
                mapping.dept_cmb2code = string.IsNullOrWhiteSpace(deptCmb2Code) ? null : deptCmb2Code.Trim();
                mapping.map_gl_dept_isactive = isActive;
                mapping.modified_by = modifierName;
                mapping.modified_date = DateTimeHelper.NowUnspecified;

                // แก้เฉพาะ mapping ใบนี้ — เดิมเคย cascade isActive ไปทุกแผนกที่ account code เดียวกัน
                // ซึ่งจะล้างค่าที่ตั้งไว้รายแผนกทิ้งโดยไม่มีใครรู้ ถ้าต้องการปิดทั้ง code ทุกแผนกจริงๆ
                // ให้ใช้ ToggleAccountCodeActiveAsync (ปุ่มในโหมด All Departments) แทน
                await _s1context.SaveChangesAsync();

                return (true, "Mapping updated successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

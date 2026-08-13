using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.BudgetControl.Gl
{
    public class ToggleActiveRequest
    {
        public string AccountCode { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public class ToggleMappingActiveRequest
    {
        public int MapGlDeptId { get; set; }
        public bool IsActive { get; set; }
    }

    public partial class GlService
    {
        public async Task<(bool success, string message)> ToggleAccountCodeActiveAsync(string accountCode, bool isActive, string employeeId)
        {
            try
            {
                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var mappings = await _s1context.MasMapGlDept
                    .Where(m => m.account_code == accountCode)
                    .ToListAsync();

                if (mappings.Count == 0)
                    return (false, $"No mappings found for Account Code {accountCode}.");

                foreach (var m in mappings)
                {
                    m.map_gl_dept_isactive = isActive;
                    m.modified_by = modifierName;
                    m.modified_date = DateTimeHelper.NowUnspecified;
                }

                await _s1context.SaveChangesAsync();
                return (true, $"Account Code {accountCode} is now {(isActive ? "Active" : "Inactive")}.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        // ปิด/เปิด mapping ใบเดียว (account code + แผนกนั้น) โดยไม่แตะแผนกอื่น — คู่กับ
        // ToggleAccountCodeActiveAsync ที่ยังใช้ปิดทั้ง account code ทุกแผนกในคราวเดียว
        public async Task<(bool success, string message)> ToggleMappingActiveAsync(int mapGlDeptId, bool isActive, string employeeId)
        {
            try
            {
                var mapping = await _s1context.MasMapGlDept
                    .FirstOrDefaultAsync(m => m.map_gl_dept_id == mapGlDeptId);

                if (mapping == null)
                    return (false, "Mapping not found.");

                mapping.map_gl_dept_isactive = isActive;
                mapping.modified_by = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                mapping.modified_date = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();
                return (true, $"Account Code {mapping.account_code} is now {(isActive ? "Active" : "Inactive")} for this department.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

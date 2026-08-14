using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Gl
{
    public class ManageMappingRequest
    {
        public int? MapGlDeptId { get; set; }
        public string AccountCode { get; set; } = string.Empty;
        public string DeptCmb2Code { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public partial class GlService
    {
        public async Task<(bool success, string message)> CreateGlDeptMappingAsync(string accountCode, string deptCmb2Code, bool isActive, string employeeId)
        {
            try
            {
                if (!IsValidAccountCode(accountCode))
                    return (false, InvalidAccountCodeMessage);

                if (!IsValidDeptCode(deptCmb2Code))
                    return (false, DeptRequiredMessage);

                // Validate duplicate
                var exists = await _s1context.MasMapGlDept
                    .AnyAsync(m => m.account_code == accountCode && m.dept_cmb2code == deptCmb2Code);

                if (exists)
                    return (false, $"Mapping already exists for Account Code {accountCode} and Department {deptCmb2Code}.");

                var creatorName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var newMapping = new MasMapGlDeptModel
                {
                    account_code = accountCode.Trim(),
                    dept_cmb2code = string.IsNullOrWhiteSpace(deptCmb2Code) ? null : deptCmb2Code.Trim(),
                    map_gl_dept_isactive = isActive,
                    created_by = creatorName,
                    created_date = DateTimeHelper.NowUnspecified
                };

                _s1context.MasMapGlDept.Add(newMapping);
                await _s1context.SaveChangesAsync();

                return (true, "Mapping created successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.Gl
{
    // ── DTO for Manage Account Codes ────────────────────────────────────────────
    public class MasMapGlDeptDto
    {
        public int MapGlDeptId { get; set; }
        public string AccountCode { get; set; } = string.Empty;

        // English description from Odoo (falls back to AccountCode when Odoo has no match)
        public string AccountDescription { get; set; } = string.Empty;

        // Thai description from Odoo
        public string AccountDescriptionTh { get; set; } = string.Empty;

        public string? DeptCmb2Code { get; set; }
        public string? DeptName { get; set; }
        public string? DeptNameE { get; set; }
        public bool IsActive { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedDate { get; set; }
        public string? ModifiedBy { get; set; }
        public DateTime? ModifiedDate { get; set; }
    }

    public class GlAccountGroupDto
    {
        public string AccountCode { get; set; } = string.Empty;
        public string AccountDescription { get; set; } = string.Empty;
        public string AccountDescriptionTh { get; set; } = string.Empty;
        public List<MasMapGlDeptDto> Mappings { get; set; } = new();
        public int ActiveMappingCount => Mappings.Count(x => x.IsActive);
        public int InactiveMappingCount => Mappings.Count - ActiveMappingCount;
    }

    public partial class GlService
    {
        // ยังพึ่ง ApplicationDBContext ตรงๆ เพราะต้องการ deptCode->deptName
        // mapping ทั้งบริษัท ซึ่ง IEmployeeLookupService ยังไม่รองรับ — เป็น known
        // deviation จาก STD ที่ตั้งใจ defer ไว้ก่อน
        public async Task<List<MasMapGlDeptDto>> GetGlDeptMappingsAsync()
        {
            var depts = await _tigercontext.PNM_Dept
                .AsNoTracking()
                .ToDictionaryAsync(
                    d => d.deptCode ?? string.Empty,
                    d => new
                    {
                        NameT = d.deptName ?? string.Empty,
                        // Cmb2NameE ว่างในหลายแผนก — fallback ชื่อไทยแทนที่จะโชว์ช่องว่าง
                        NameE = string.IsNullOrWhiteSpace(d.deptNameE) ? (d.deptName ?? string.Empty) : d.deptNameE
                    },
                    StringComparer.OrdinalIgnoreCase);

            var mappings = await _s1context.MasMapGlDept
                .AsNoTracking()
                .OrderBy(m => m.account_code)
                .ThenBy(m => m.dept_cmb2code)
                .ToListAsync();

            var result = new List<MasMapGlDeptDto>(mappings.Count);
            foreach (var m in mappings)
            {
                var deptName = string.Empty;
                var deptNameE = string.Empty;
                if (!string.IsNullOrEmpty(m.dept_cmb2code) &&
                    depts.TryGetValue(m.dept_cmb2code, out var dept))
                {
                    deptName = dept.NameT;
                    deptNameE = dept.NameE;
                }

                result.Add(new MasMapGlDeptDto
                {
                    MapGlDeptId = m.map_gl_dept_id,
                    AccountCode = m.account_code,
                    DeptCmb2Code = m.dept_cmb2code,
                    DeptName = deptName,
                    DeptNameE = deptNameE,
                    IsActive = m.map_gl_dept_isactive,
                    CreatedBy = m.created_by,
                    CreatedDate = m.created_date,
                    ModifiedBy = m.modified_by,
                    ModifiedDate = m.modified_date
                });
            }

            // ดึง AccountName จาก Odoo แบบ batch แล้วแนบมากับ response เลย — หน้า GLManagement
            // จะได้ไม่ต้องยิง /api/budget/account-descriptions รอบสองแล้วแคชเองใน sessionStorage
            var accountCodes = result
                .Select(r => r.AccountCode)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct()
                .ToList();

            Dictionary<string, (string? name, string? nameTh)> accountNameDict = new();

            try
            {
                accountNameDict = await _glAccountService.GetAccountNamesAsync(accountCodes);
            }
            catch
            {
                // ถ้า Odoo มีปัญหา ให้หน้าเว็บยังขึ้น AccountCode ได้ก่อน
                accountNameDict = new Dictionary<string, (string? name, string? nameTh)>();
            }

            foreach (var r in result)
            {
                if (accountNameDict.TryGetValue(r.AccountCode, out var account))
                {
                    r.AccountDescription = account.name ?? r.AccountCode;
                    r.AccountDescriptionTh = account.nameTh ?? string.Empty;
                }
                else
                {
                    r.AccountDescription = r.AccountCode;
                    r.AccountDescriptionTh = string.Empty;
                }
            }

            return result;
        }

        public async Task<List<GlAccountGroupDto>> GetGlAccountGroupsAsync()
        {
            var mappings = await GetGlDeptMappingsAsync();

            return mappings
                .GroupBy(x => x.AccountCode, StringComparer.OrdinalIgnoreCase)
                .Select(group => new GlAccountGroupDto
                {
                    AccountCode = group.Key,
                    AccountDescription = group.First().AccountDescription,
                    AccountDescriptionTh = group.First().AccountDescriptionTh,
                    Mappings = group
                        .OrderBy(x => x.DeptCmb2Code)
                        .ToList()
                })
                .OrderBy(x => x.AccountCode)
                .ToList();
        }
    }
}

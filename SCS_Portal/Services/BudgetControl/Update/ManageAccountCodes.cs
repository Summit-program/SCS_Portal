using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.BudgetControl;
using SCS_Portal.Services.ServiceInterfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SCS_Portal.Services.BudgetControl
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

    public class ManageMappingRequest
    {
        public int? MapGlDeptId { get; set; }
        public string AccountCode { get; set; } = string.Empty;
        public string DeptCmb2Code { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public class DeleteMappingRequest
    {
        public int MapGlDeptId { get; set; }
    }

    public partial class BudgetControlService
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

        // ยังพึ่ง ApplicationDBContext ตรงๆ เพราะต้องการ deptCode->deptName
        // mapping ทั้งบริษัท ซึ่ง IEmployeeLookupService ยังไม่รองรับ — เป็น known
        // deviation จาก STD ที่ตั้งใจ defer ไว้ก่อน
        public async Task<List<DeptDto>> GetTigerDepartmentsAsync()
        {
            return await _tigercontext.PNM_Dept
                .AsNoTracking()
                .Where(d => d.deptCode != null && d.deptCode != "" && d.deptCode != PlaceholderDeptCode)
                .OrderBy(d => d.deptCode)
                .Select(d => new DeptDto
                {
                    DeptCode = d.deptCode!,
                    DeptName = d.deptName ?? d.deptCode!,
                    // Cmb2NameE ว่างในหลายแผนก — fallback ชื่อไทยแทนที่จะโชว์ช่องว่าง
                    DeptNameE = string.IsNullOrWhiteSpace(d.deptNameE)
                                  ? (d.deptName ?? d.deptCode!)
                                  : d.deptNameE
                })
                .ToListAsync();
        }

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

        // หน้า GLManagement บังคับให้พิมพ์ได้เฉพาะตัวเลขอยู่แล้ว แต่ JS ข้ามได้ (DevTools/Postman)
        // จึงกันซ้ำอีกชั้นตรงนี้ — account code เป็นเลข GL ล้วน ไม่เกิน 10 หลัก
        private static bool IsValidAccountCode(string? accountCode)
        {
            var code = (accountCode ?? string.Empty).Trim();
            return code.Length is > 0 and <= 10 && code.All(char.IsAsciiDigit);
        }

        private const string InvalidAccountCodeMessage = "Account Code must contain numbers only (up to 10 digits).";

        // Tiger carries a placeholder department row whose code and both names are a single "-"
        // (the GL Management dropdown renders it as "- - -"). It is not a department, but it is
        // non-empty and sorts ahead of every real code, so a plain dropdown preselects it and a
        // mapping silently lands on it. Keep it out of the list and reject it on the way in.
        private const string PlaceholderDeptCode = "-";

        private const string DeptRequiredMessage = "Department is required.";

        private static bool IsValidDeptCode(string? deptCmb2Code)
        {
            var code = (deptCmb2Code ?? string.Empty).Trim();
            return code.Length > 0 && code != PlaceholderDeptCode;
        }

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

        public async Task<(bool success, string message)> DeleteGlDeptMappingAsync(int id, string employeeId)
        {
            try
            {
                var mapping = await _s1context.MasMapGlDept
                    .FirstOrDefaultAsync(m => m.map_gl_dept_id == id);

                if (mapping == null)
                    return (false, "Mapping not found.");

                _s1context.MasMapGlDept.Remove(mapping);
                await _s1context.SaveChangesAsync();

                return (true, "Mapping deleted successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

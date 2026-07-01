using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        public async Task<List<MasMapGlDeptDto>> GetGlDeptMappingsAsync()
        {
            var depts = await _tigercontext.PNM_Dept
                .AsNoTracking()
                .ToDictionaryAsync(d => d.deptCode ?? string.Empty, d => d.deptName ?? string.Empty, StringComparer.OrdinalIgnoreCase);

            var mappings = await _s1context.MasMapGlDept
                .AsNoTracking()
                .OrderBy(m => m.account_code)
                .ThenBy(m => m.dept_cmb2code)
                .ToListAsync();

            var result = new List<MasMapGlDeptDto>(mappings.Count);
            foreach (var m in mappings)
            {
                var deptName = string.Empty;
                if (!string.IsNullOrEmpty(m.dept_cmb2code))
                {
                    depts.TryGetValue(m.dept_cmb2code, out deptName);
                }

                result.Add(new MasMapGlDeptDto
                {
                    MapGlDeptId = m.map_gl_dept_id,
                    AccountCode = m.account_code,
                    DeptCmb2Code = m.dept_cmb2code,
                    DeptName = deptName,
                    IsActive = m.map_gl_dept_isactive,
                    CreatedBy = m.created_by,
                    CreatedDate = m.created_date,
                    ModifiedBy = m.modified_by,
                    ModifiedDate = m.modified_date
                });
            }

            return result;
        }

        public async Task<List<DeptDto>> GetTigerDepartmentsAsync()
        {
            return await _tigercontext.PNM_Dept
                .AsNoTracking()
                .Where(d => d.deptCode != null && d.deptCode != "")
                .OrderBy(d => d.deptCode)
                .Select(d => new DeptDto
                {
                    DeptCode = d.deptCode!,
                    DeptName = d.deptName ?? d.deptCode!
                })
                .ToListAsync();
        }

        public async Task<(bool success, string message)> ToggleAccountCodeActiveAsync(string accountCode, bool isActive, string employeeId)
        {
            try
            {
                var person = await _tigercontext.PNT_Person
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.PersonCode == employeeId);
                var modifierName = person != null ? $"{person.FnameE} {person.LnameE}" : employeeId;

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

        public async Task<(bool success, string message)> CreateGlDeptMappingAsync(string accountCode, string deptCmb2Code, bool isActive, string employeeId)
        {
            try
            {
                // Validate duplicate
                var exists = await _s1context.MasMapGlDept
                    .AnyAsync(m => m.account_code == accountCode && m.dept_cmb2code == deptCmb2Code);

                if (exists)
                    return (false, $"Mapping already exists for Account Code {accountCode} and Department {deptCmb2Code}.");

                var person = await _tigercontext.PNT_Person
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.PersonCode == employeeId);
                var creatorName = person != null ? $"{person.FnameE} {person.LnameE}" : employeeId;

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

                var person = await _tigercontext.PNT_Person
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.PersonCode == employeeId);
                var modifierName = person != null ? $"{person.FnameE} {person.LnameE}" : employeeId;

                mapping.account_code = accountCode.Trim();
                mapping.dept_cmb2code = string.IsNullOrWhiteSpace(deptCmb2Code) ? null : deptCmb2Code.Trim();
                mapping.map_gl_dept_isactive = isActive;
                mapping.modified_by = modifierName;
                mapping.modified_date = DateTimeHelper.NowUnspecified;

                // Cascading status update: update all other mappings with the same account code to have the same active status
                var otherMappings = await _s1context.MasMapGlDept
                    .Where(m => m.map_gl_dept_id != id && m.account_code == mapping.account_code)
                    .ToListAsync();
                foreach (var om in otherMappings)
                {
                    om.map_gl_dept_isactive = isActive;
                    om.modified_by = modifierName;
                    om.modified_date = DateTimeHelper.NowUnspecified;
                }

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

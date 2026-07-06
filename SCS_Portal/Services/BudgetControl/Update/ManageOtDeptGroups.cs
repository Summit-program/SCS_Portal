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
        // ยังพึ่ง ApplicationDBContext ตรงๆ เพราะต้องการ deptCode->deptName
        // mapping ทั้งบริษัท ซึ่ง IEmployeeLookupService ยังไม่รองรับ — เป็น known
        // deviation จาก STD ที่ตั้งใจ defer ไว้ก่อน
        public async Task<List<OtDeptGroupMappingDto>> GetOtDeptGroupMappingsAsync()
        {
            var depts = await _tigercontext.PNM_Dept
                .AsNoTracking()
                .ToDictionaryAsync(d => d.deptCode ?? string.Empty, d => d.deptName ?? string.Empty, StringComparer.OrdinalIgnoreCase);

            var mappings = await _s1context.MasMapOtDeptGroup
                .AsNoTracking()
                .OrderBy(m => m.ot_sortorder)
                .ThenBy(m => m.dept_cmb2code)
                .ToListAsync();

            var result = new List<OtDeptGroupMappingDto>(mappings.Count);
            foreach (var m in mappings)
            {
                depts.TryGetValue(m.dept_cmb2code, out var tigerDeptName);

                result.Add(new OtDeptGroupMappingDto
                {
                    Id            = m.map_ot_dept_group_id,
                    DeptCmb2Code  = m.dept_cmb2code,
                    TigerDeptName = tigerDeptName,
                    ShortName     = m.ot_dept_shortname,
                    GroupName     = m.ot_group_name,
                    SortOrder     = m.ot_sortorder,
                    IsActive      = m.map_ot_dept_group_isactive,
                    CreatedBy     = m.created_by,
                    CreatedDate   = m.created_date,
                    ModifiedBy    = m.modified_by,
                    ModifiedDate  = m.modified_date
                });
            }

            return result;
        }

        public async Task<(bool success, string message)> CreateOtDeptGroupMappingAsync(
            string deptCmb2Code, string shortName, string groupName, int sortOrder, bool isActive, string employeeId)
        {
            try
            {
                var exists = await _s1context.MasMapOtDeptGroup
                    .AnyAsync(m => m.dept_cmb2code == deptCmb2Code);

                if (exists)
                    return (false, $"Department {deptCmb2Code} is already mapped.");

                var creatorName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var newMapping = new MasMapOtDeptGroupModel
                {
                    dept_cmb2code            = deptCmb2Code.Trim(),
                    ot_dept_shortname        = shortName.Trim(),
                    ot_group_name            = groupName.Trim(),
                    ot_sortorder             = sortOrder,
                    map_ot_dept_group_isactive = isActive,
                    created_by               = creatorName,
                    created_date             = DateTimeHelper.NowUnspecified
                };

                _s1context.MasMapOtDeptGroup.Add(newMapping);
                await _s1context.SaveChangesAsync();

                return (true, "Mapping created successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<(bool success, string message)> UpdateOtDeptGroupMappingAsync(
            int id, string deptCmb2Code, string shortName, string groupName, int sortOrder, bool isActive, string employeeId)
        {
            try
            {
                var mapping = await _s1context.MasMapOtDeptGroup
                    .FirstOrDefaultAsync(m => m.map_ot_dept_group_id == id);

                if (mapping == null)
                    return (false, "Mapping not found.");

                if (mapping.dept_cmb2code != deptCmb2Code)
                {
                    var exists = await _s1context.MasMapOtDeptGroup
                        .AnyAsync(m => m.map_ot_dept_group_id != id && m.dept_cmb2code == deptCmb2Code);

                    if (exists)
                        return (false, $"Department {deptCmb2Code} is already mapped.");
                }

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                mapping.dept_cmb2code            = deptCmb2Code.Trim();
                mapping.ot_dept_shortname        = shortName.Trim();
                mapping.ot_group_name            = groupName.Trim();
                mapping.ot_sortorder             = sortOrder;
                mapping.map_ot_dept_group_isactive = isActive;
                mapping.modified_by              = modifierName;
                mapping.modified_date            = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();

                return (true, "Mapping updated successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<(bool success, string message)> DeleteOtDeptGroupMappingAsync(int id, string employeeId)
        {
            try
            {
                var mapping = await _s1context.MasMapOtDeptGroup
                    .FirstOrDefaultAsync(m => m.map_ot_dept_group_id == id);

                if (mapping == null)
                    return (false, "Mapping not found.");

                _s1context.MasMapOtDeptGroup.Remove(mapping);
                await _s1context.SaveChangesAsync();

                return (true, "Mapping deleted successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<(bool success, string message)> ToggleOtDeptGroupActiveAsync(int id, bool isActive, string employeeId)
        {
            try
            {
                var mapping = await _s1context.MasMapOtDeptGroup
                    .FirstOrDefaultAsync(m => m.map_ot_dept_group_id == id);

                if (mapping == null)
                    return (false, "Mapping not found.");

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);

                mapping.map_ot_dept_group_isactive = isActive;
                mapping.modified_by   = modifierName;
                mapping.modified_date = DateTimeHelper.NowUnspecified;

                await _s1context.SaveChangesAsync();

                return (true, $"Mapping is now {(isActive ? "Active" : "Inactive")}.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

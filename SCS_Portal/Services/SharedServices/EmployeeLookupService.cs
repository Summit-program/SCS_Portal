using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.SharedServices
{
    public class EmployeeLookupService : IEmployeeLookupService
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IMemoryCache _cache;

        public EmployeeLookupService(ApplicationDBContext tigercontext, IMemoryCache cache)
        {
            _tigercontext = tigercontext;
            _cache = cache;
        }

        public EmployeeInfo? GetEmployeeByCode(string personCode)
        {
            var person = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonCode == personCode && p.ResignStatus == true && p.ChkDeletePerson == true);

            if (person == null) return null;

            var group = _tigercontext.PNM_Group
                .FirstOrDefault(g => g.GroupID == person.GroupCode);

            var dept = _tigercontext.PNM_Dept
                .FirstOrDefault(d => d.deptID == person.deptID);

            return new EmployeeInfo
            {
                PersonId = person.PersonID,
                PersonCode = person.PersonCode ?? string.Empty,
                Name = $"{person.FnameE} {person.LnameE}".Trim(),
                GroupCode = person.GroupCode,
                GroupName = group?.GroupCode,
                DepartmentName = dept?.deptName
            };
        }

        public EmployeeInfo? GetEmployeeById(decimal personId)
        {
            var person = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonID == personId && p.ResignStatus == true && p.ChkDeletePerson == true);

            if (person == null) return null;

            var group = _tigercontext.PNM_Group
                .FirstOrDefault(g => g.GroupID == person.GroupCode);

            var dept = _tigercontext.PNM_Dept
                .FirstOrDefault(d => d.deptID == person.deptID);

            return new EmployeeInfo
            {
                PersonId = person.PersonID,
                PersonCode = person.PersonCode ?? string.Empty,
                Name = $"{person.FnameE} {person.LnameE}".Trim(),
                GroupCode = person.GroupCode,
                GroupName = group?.GroupCode,
                DepartmentName = dept?.deptName
            };
        }

        public ApproverInfo? GetApproverForEmployee(string employeePersonCode)
        {
            var employee = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonCode == employeePersonCode);

            if (employee == null) return null;

            return GetApproverForGroupId(employee.GroupCode);
        }

        public ApproverInfo? GetApproverForEmployee(decimal employeePersonId)
        {
            var employee = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonID == employeePersonId);

            if (employee == null) return null;

            return GetApproverForGroupId(employee.GroupCode);
        }

        public ApproverInfo? GetApproverForGroup(string groupCode)
        {
            var approveGroup = _tigercontext.TAM_ApproveGroup
                .FirstOrDefault(g => g.groupcode == groupCode);

            if (approveGroup?.personid1 == null) return null;

            var approver = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonID == approveGroup.personid1);

            if (approver == null) return null;

            return new ApproverInfo
            {
                PersonId = approver.PersonID,
                PersonCode = approver.PersonCode ?? string.Empty,
                Name = $"{approver.FnameE} {approver.LnameE}".Trim()
            };
        }

        private ApproverInfo? GetApproverForGroupId(decimal groupId)
        {
            var group = _tigercontext.PNM_Group
                .FirstOrDefault(g => g.GroupCode != null && g.GroupID == groupId);

            if (group == null || group.GroupCode == null) return null;

            return GetApproverForGroup(group.GroupCode);
        }

        public List<int> GetEmployeeIdsUnderApprover(decimal approverPersonId)
        {
            var approveGroups = _tigercontext.TAM_ApproveGroup
                .Where(g => g.personid1 == approverPersonId)
                .ToList();

            var result = new List<int>();

            foreach (var ag in approveGroups)
            {
                var group = _tigercontext.PNM_Group
                    .FirstOrDefault(g => g.GroupCode == ag.groupcode);
                if (group == null) continue;

                var empIds = _tigercontext.PNT_Person
                    .Where(p => p.GroupCode == group.GroupID && p.PersonCode != null)
                    .Select(p => p.PersonCode)
                    .ToList()
                    .Where(code => int.TryParse(code, out _))
                    .Select(code => int.Parse(code!))
                    .ToList();

                result.AddRange(empIds);
            }

            return result.Distinct().ToList();
        }

        public Dictionary<int, string> GetEmployeeNames(IEnumerable<int> empIds)
        {
            var empCodes = empIds.Select(id => id.ToString()).ToList();

            // Tiger HR can hold duplicate/ghost rows per PersonCode; de-dup preferring the active
            // row and skip non-numeric codes so ToDictionary can't throw on a duplicate key.
            return _tigercontext.PNT_Person
                .Where(p => p.PersonCode != null && empCodes.Contains(p.PersonCode))
                .Select(p => new { p.PersonCode, FullName = $"{p.FnameE} {p.LnameE}".Trim(), p.ResignStatus, p.ChkDeletePerson })
                .AsEnumerable()
                .Where(p => int.TryParse(p.PersonCode, out _))
                .GroupBy(p => int.Parse(p.PersonCode!))
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.ChkDeletePerson)
                          .ThenByDescending(x => x.ResignStatus)
                          .First().FullName);
        }

        public async Task<string> GetEmployeeNameAsync(string personCode)
        {
            var person = await _tigercontext.PNT_Person
                .Where(p => p.PersonCode == personCode)
                .Select(p => new { p.FnameE, p.LnameE })
                .FirstOrDefaultAsync();
            return person != null ? $"{person.FnameE} {person.LnameE}".Trim() : personCode;
        }

        public Dictionary<string, string> GetDeptMap() =>
            _cache.GetOrCreate(AppConstants.CacheKeys.TigerHRDeptMap, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
                return _tigercontext.PNT_Person
                    .Where(p => p.ResignStatus == true && p.ChkDeletePerson == true)
                    .Join(_tigercontext.PNM_Dept, p => p.deptID, d => d.deptID,
                        (p, d) => new { FullName = (p.FnameE + " " + p.LnameE).Trim(), d.deptName })
                    .AsEnumerable()
                    .GroupBy(x => x.FullName)
                    .ToDictionary(g => g.Key, g => g.First().deptName ?? "");
            })!;
    }
}

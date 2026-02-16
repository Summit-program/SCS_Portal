using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.SharedServices
{
    public class EmployeeLookupService : IEmployeeLookupService
    {
        private readonly ApplicationDBContext _tigercontext;

        public EmployeeLookupService(ApplicationDBContext tigercontext)
        {
            _tigercontext = tigercontext;
        }

        public EmployeeInfo? GetEmployeeByCode(string personCode)
        {
            var person = _tigercontext.PNT_Person
                .FirstOrDefault(p => p.PersonCode == personCode && p.ResignStatus == true);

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
                .FirstOrDefault(p => p.PersonID == personId && p.ResignStatus == true);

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

            return _tigercontext.PNT_Person
                .Where(p => p.PersonCode != null && empCodes.Contains(p.PersonCode))
                .ToDictionary(
                    p => int.Parse(p.PersonCode!),
                    p => $"{p.FnameE} {p.LnameE}".Trim()
                );
        }
    }
}

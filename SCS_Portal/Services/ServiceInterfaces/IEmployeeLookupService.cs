using SCS_Portal.Models.TigerEHR;

namespace SCS_Portal.Services.ServiceInterfaces
{
    public class ApproverInfo
    {
        public decimal PersonId { get; set; }
        public string PersonCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    public class EmployeeInfo
    {
        public decimal PersonId { get; set; }
        public string PersonCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public decimal GroupCode { get; set; }
        public string? GroupName { get; set; }
        public string? DepartmentName { get; set; }
    }

    public interface IEmployeeLookupService
    {
        EmployeeInfo? GetEmployeeByCode(string personCode);
        EmployeeInfo? GetEmployeeById(decimal personId);

        ApproverInfo? GetApproverForEmployee(string employeePersonCode);
        ApproverInfo? GetApproverForEmployee(decimal employeePersonId);
        ApproverInfo? GetApproverForGroup(string groupCode);

        List<int> GetEmployeeIdsUnderApprover(decimal approverPersonId);

        Dictionary<int, string> GetEmployeeNames(IEnumerable<int> empIds);

        Task<string> GetEmployeeNameAsync(string personCode);

        Dictionary<string, string> GetDeptMap();
    }
}

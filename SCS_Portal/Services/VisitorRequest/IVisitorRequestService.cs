using Microsoft.AspNetCore.Http;

namespace SCS_Portal.Services.VisitorRequest
{
    public interface IVisitorRequestService
    {
        VisitorRequestCreateVM GetCreatePageData(string employeeCode);
        VisitorRequestEditData? GetEditData(int id);
        List<string> GetResponsiblePersonsByDept(string deptCode);
        Task<(bool success, string message)> CreateAsync(VisitorRequestCreateRequest req, IFormFileCollection files, string employeeCode);
        Task<(bool success, string message)> UpdateAsync(VisitorRequestEditRequest req, IFormFileCollection files, string employeeCode);
        Task<(bool success, string message, bool notify)> CancelAsync(int id, string employeeCode);
        VisitorDatatableResponse GetDatatable(VisitorDatatableParams p);
        AllRequestsDatatableResponse GetAllRequestsDatatable(AllRequestsDatatableParams p);
        VisitorDashboardResult GetDashboard(string? from, string? to);
        (byte[] bytes, string fileName) ExportAllRequestsExcel(AllRequestsDatatableParams p);
        List<string> GetDeptCodes();
        ApprovalEmailRecipients GetApprovalEmailRecipients(int id);
        string? GetRequesterEmail(int id);
        RetroactiveStatsResult GetRetroactiveStats(string? dateFrom, string? dateTo);
        Task<(bool success, string message)> SaveGaCommentAsync(int id, string? comment, string employeeCode);
        VisitorDetail? GetDetail(int id);
        Task<(bool success, string message)> ApproveAsync(int id, string employeeCode);
        Task<(bool success, string message)> RejectAsync(int id, string reason, string employeeCode);
        GateDatatableResponse GetGateDatatable(GateDatatableParams p);
        Task<(bool success, string message)> SetArrivalAsync(int id, string status, string? note, string employeeCode);
        Task<(bool success, string message)> SetMaterialGateAsync(int id, string status, string? note, string employeeCode);
        Task<(bool success, string message)> SetMaterialOutAsync(int id, List<MaterialOutCheckItem> items, string employeeCode);

        // Job-closure lifecycle (§6.7–6.9)
        ClosureDatatableResponse GetClosureDatatable(ClosureDatatableParams p);
        Task<(bool success, string message, bool notify)> CloseVisitAsync(int id, string outcome, string employeeCode);
        Task<(bool success, string message)> SetSafetyAsync(int id, bool safetyRelated, string? actionsNote, bool safetyClosed, string employeeCode);
        Task<(bool success, string message)> CloseSafetyAsync(int id, string employeeCode);
        Task<(bool success, string message)> CloseMaterialReturnAsync(int id, string employeeCode);
        Task<(bool success, string message)> SaveSheAsync(VisitorSheSaveRequest req, string employeeCode);
    }
}

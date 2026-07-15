namespace SCS_Portal.Services.PMCheckSheet
{
    public interface IPMCheckSheetService
    {
        Task<List<CheckItemDto>> GetCheckItemsAsync(string dept, int workCenterId);
        Task<List<CheckResultDto>> GetCheckResultsAsync();
        Task<List<string>> GetDepartmentsAsync();
        Task<CheckSheetDatatableResponse> GetDatatableAsync(CheckSheetDatatableParams p);
        Task<(byte[] bytes, string fileName)> ExportExcelAsync(CheckSheetDatatableParams p);
        Task<CheckSheetDetailDto?> GetCheckSheetDetailAsync(int checkSheetId);
        Task<(bool success, string message)> CreateCheckSheetAsync(CreateCheckSheetRequest request, string employeeId);
        Task<(bool success, string message)> UpdateCheckSheetAsync(UpdateCheckSheetRequest request, string employeeId);
        Task<(bool success, string message)> ApproveCheckSheetAsync(int checkSheetId, bool approved, string employeeId);
        Task<(bool success, string message)> DeleteCheckSheetAsync(int checkSheetId);

        // Manage pages (master data)
        Task<List<ManageCheckItemRow>> GetManageCheckItemsAsync();
        Task<(bool success, string message)> CreateCheckItemAsync(CreateCheckItemRequest request, string employeeId);
        Task<(bool success, string message)> UpdateCheckItemAsync(UpdateCheckItemRequest request, string employeeId);
        Task<(bool success, string message)> DeleteCheckItemAsync(int checkItemId, string employeeId);
        Task<(bool success, string message)> CopyCheckItemsAsync(string dept, int? sourceWorkCenterId, int targetWorkCenterId, string employeeId);
        Task<List<ManageCheckResultRow>> GetManageCheckResultsAsync();
        Task<(bool success, string message)> CreateCheckResultAsync(CreateCheckResultRequest request, string employeeId);
        Task<(bool success, string message)> UpdateCheckResultAsync(UpdateCheckResultRequest request, string employeeId);
        Task<(bool success, string message)> DeleteCheckResultAsync(int checkResultId, string employeeId);
    }
}

namespace SCS_Portal.Services.DummyTracking
{
    public interface IDummyTrackingService
    {
        Task<DummyTrackingDatatableResponse> GetDatatableAsync(DummyTrackingDatatableParams p);
        Task<DummyTrackingDetailResponse?> GetByIdAsync(int id);
        Task<(bool success, string message)> CreateAsync(CreateDummyTrackingRequest request, string adjusterEmployeeId);
        Task<(bool success, string message)> UpdateAsync(UpdateDummyTrackingRequest request, string adjusterEmployeeId);
        Task<(bool success, string message)> ApproveAsync(int id, bool approved, bool result, string leaderEmployeeId);
        Task<(bool success, string message)> DeleteAsync(int id);
        Task<(byte[] bytes, string fileName)> ExportExcelAsync(DummyTrackingDatatableParams p);
    }
}

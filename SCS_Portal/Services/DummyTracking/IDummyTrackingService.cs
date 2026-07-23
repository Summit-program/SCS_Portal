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

        // Manage Camera (master data)
        Task<List<CameraDto>> GetCamerasAsync();
        Task<ManageCameraPageModel> GetManageCamerasAsync();
        Task<(bool success, string message)> CreateCameraAsync(string name, int? sortOrder, string employeeId);
        Task<(bool success, string message)> UpdateCameraAsync(int cameraId, string name, int? sortOrder, bool isActive, string employeeId);
        Task<(bool success, string message)> DeleteCameraAsync(int cameraId, string employeeId);
        Task<(bool success, string message)> CreateCamReasonAsync(int cameraId, string desc, string employeeId);
        Task<(bool success, string message)> UpdateCamReasonAsync(int reasonCamId, string desc, bool isActive, string employeeId);
        Task<(bool success, string message)> DeleteCamReasonAsync(int reasonCamId, string employeeId);
        Task<(bool success, string message)> ToggleMachineCameraAsync(int workCenterId, int cameraId, bool has, string employeeId);
    }
}

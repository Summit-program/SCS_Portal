namespace SCS_Portal.Services.Home
{
    public interface IHomeService
    {
        Task LogLoginAsync(string empId, bool success, string? failReason, string? ipAddress, string? userAgent);
    }
}

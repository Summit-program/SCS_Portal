using SCS_Portal.Models;

namespace SCS_Portal.Services.Dashboard
{
    public interface IDashboardService
    {
        Task<DashboardViewModel> GetDashboardAsync(int period, DateTime? from = null, DateTime? to = null);
    }
}
using SCS_Portal.Models;

namespace SCS_Portal.Services.ServiceInterfaces
{
    public interface IDashboardService
    {
        Task<DashboardViewModel> GetDashboardAsync(int period);
    }
}

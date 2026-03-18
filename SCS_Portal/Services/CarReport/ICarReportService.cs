namespace SCS_Portal.Services.CarReport
{
    public interface ICarReportService
    {
        CarReportResult GetReportData(DateTime from, DateTime to, int? carId, string? groupCode);
    }

    public class CarReportResult
    {
        public UsageStatsDto UsageStats { get; set; } = new();
        public List<DepartmentStatDto> DepartmentStats { get; set; } = new();
        public List<MileageStatDto> MileageStats { get; set; } = new();
        public List<MaintenanceStatDto> MaintenanceStats { get; set; } = new();
        public List<RecentBookingDto> RecentBookings { get; set; } = new();
        public List<CarStatusDto> CarStatuses { get; set; } = new();
    }

    public class UsageStatsDto
    {
        public int Total { get; set; }
        public int Approved { get; set; }
        public int Rejected { get; set; }
        public int Canceled { get; set; }
        public int Pending { get; set; }
        public List<DailyTrendDto> DailyTrend { get; set; } = new();
    }

    public class DailyTrendDto
    {
        public string Date { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class DepartmentStatDto
    {
        public string Department { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class MileageStatDto
    {
        public string CarPlate { get; set; } = string.Empty;
        public string CarName { get; set; } = string.Empty;
        public int CurrentMileage { get; set; }
        public int TotalMileageUsedByCar { get; set; }
        public int? NextMaintenanceMileage { get; set; }
        public int? KmUntilService { get; set; }
        public List<DailyUsageDto> TotalMileageUsage { get; set; } = new();
    }

    public class DailyUsageDto
    {
        public string Date { get; set; } = string.Empty;
        public int Distance { get; set; }
    }

    public class MaintenanceStatDto
    {
        public string CarPlate { get; set; } = string.Empty;
        public string CarName { get; set; } = string.Empty;
        public string? LastMaintenance { get; set; }
        public string? NextMaintenanceDate { get; set; }
        public int? NextMaintenanceMileage { get; set; }
        public int CurrentMileage { get; set; }
        public int? KmUntilService { get; set; }
        public string MaintenanceStatus { get; set; } = string.Empty;
    }

    public class RecentBookingDto
    {
        public int Id { get; set; }
        public string Car { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Employee { get; set; } = string.Empty;
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public string? Reason { get; set; }
        public string Status { get; set; } = string.Empty;
        public int Duration { get; set; }
    }

    public class CarStatusDto
    {
        public string Plate { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Image { get; set; } = string.Empty;
        public string? NextMaintenanceDate { get; set; }
        public int? KmUntilService { get; set; }
        public string MaintenanceStatus { get; set; } = string.Empty;
    }
}

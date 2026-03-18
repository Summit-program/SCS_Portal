namespace SCS_Portal.Models
{
    public class DashboardViewModel
    {
        // Header
        public int SelectedPeriod { get; set; }
        public string CurrentDate { get; set; } = "";
        public string CurrentTime { get; set; } = "";
        public string? FilterDateFrom { get; set; }
        public string? FilterDateTo { get; set; }

        // Top 4 stat cards
        public int TodayRoomBookings { get; set; }
        public double RoomBookingTrend { get; set; }
        public string RoomBookingTrendDirection { get; set; } = "neutral";
        public int TodayCarBookings { get; set; }
        public double CarBookingTrend { get; set; }
        public string CarBookingTrendDirection { get; set; } = "neutral";
        public int ActiveBookings { get; set; }
        public int PendingApprovals { get; set; }

        // Period totals
        public int TotalPeriodRoomBookings { get; set; }
        public int TotalPeriodCarBookings { get; set; }

        // KPI Row 1
        public double OccupancyRatePeriod { get; set; }
        public double AvgMeetingDuration { get; set; }
        public double CancellationRate { get; set; }
        public double CarUtilizationRatePeriod { get; set; }
        public double AvgCarBookingDuration { get; set; }
        public double CarCancellationRate { get; set; }

        // KPI Row 2
        public double AvgRoomLeadTimeDays { get; set; }
        public double LastMinuteRoomRate { get; set; }
        public double RoomTurnoverRate { get; set; }
        public double AvgCarLeadTimeDays { get; set; }
        public double LastMinuteCarRate { get; set; }
        public double CarTurnoverRate { get; set; }

        // Room availability
        public int OccupiedRooms { get; set; }
        public int ReservedRooms { get; set; }
        public int AvailableRooms { get; set; }
        public int TotalRooms { get; set; }

        // Car availability
        public int UsedCars { get; set; }
        public int ReservedCars { get; set; }
        public int AvailableCars { get; set; }
        public int TotalCars { get; set; }

        // Chart data - Booking Trends
        public List<BookingTrendItem> BookingTrends { get; set; } = new();

        // Room status distribution
        public double ApprovedPercentage { get; set; }
        public double PendingPercentage { get; set; }
        public double RejectedPercentage { get; set; }
        public double CancelledPercentage { get; set; }

        // Car status distribution
        public double CarApprovedPercentage { get; set; }
        public double CarPendingPercentage { get; set; }
        public double CarRejectedPercentage { get; set; }
        public double CarCancelledPercentage { get; set; }

        // Peak hours heatmap
        public List<HeatmapItem> PeakHoursHeatmap { get; set; } = new();

        // Lists
        public List<RecentRoomBookingItem> RecentBookings { get; set; } = new();
        public List<RecentCarBookingItem> RecentCarBookings { get; set; } = new();
        public List<PopularRoomItem> PopularRooms { get; set; } = new();
        public List<PopularCarItem> PopularCars { get; set; } = new();
        public List<DepartmentUsageItem> DepartmentUsage { get; set; } = new();
        public List<DepartmentUsageItem> DepartmentCarUsage { get; set; } = new();
        public List<UpcomingRoomItem> UpcomingToday { get; set; } = new();
        public List<UpcomingCarItem> UpcomingCarsToday { get; set; } = new();
        public List<ActiveCarTripItem> ActiveCarTrips { get; set; } = new();
        public List<MaintenanceCarItem> CarsNeedingMaintenance { get; set; } = new();
    }

    // Nested item classes

    public class BookingTrendItem
    {
        public string date { get; set; } = "";
        public int roomBookings { get; set; }
        public int carBookings { get; set; }
        public int totalBookings { get; set; }
    }

    public class HeatmapItem
    {
        public string day { get; set; } = "";
        public int hour { get; set; }
        public int count { get; set; }
    }

    public class RecentRoomBookingItem
    {
        public int booking_id { get; set; }
        public string booking_title { get; set; } = "";
        public DateTime booking_from { get; set; }
        public DateTime booking_to { get; set; }
        public string booking_request_status { get; set; } = "";
        public string emp_id { get; set; } = "";
        public string RoomName { get; set; } = "";
        public string RoomShortName { get; set; } = "";
        public string Location { get; set; } = "";
        public int booking_participant_number { get; set; }
        public DateTime created_date { get; set; }
    }

    public class RecentCarBookingItem
    {
        public int car_booking_id { get; set; }
        public string car_booking_title { get; set; } = "";
        public DateTime car_booking_from { get; set; }
        public DateTime car_booking_to { get; set; }
        public string car_booking_request_status { get; set; } = "";
        public string emp_id { get; set; } = "";
        public string CarMake { get; set; } = "";
        public string CarModel { get; set; } = "";
        public string CarPlate { get; set; } = "";
        public string Category { get; set; } = "";
        public string? car_booking_reason { get; set; }
        public DateTime created_date { get; set; }
    }

    public class PopularRoomItem
    {
        public string RoomName { get; set; } = "";
        public string RoomShortName { get; set; } = "";
        public string Location { get; set; } = "";
        public int BookingCount { get; set; }
        public int Capacity { get; set; }
    }

    public class PopularCarItem
    {
        public string CarMake { get; set; } = "";
        public string CarModel { get; set; } = "";
        public string CarPlate { get; set; } = "";
        public string Category { get; set; } = "";
        public int BookingCount { get; set; }
        public int? Seats { get; set; }
    }

    public class DepartmentUsageItem
    {
        public string DepartmentName { get; set; } = "";
        public int BookingCount { get; set; }
    }

    public class UpcomingRoomItem
    {
        public string booking_title { get; set; } = "";
        public DateTime booking_from { get; set; }
        public DateTime booking_to { get; set; }
        public string RoomName { get; set; } = "";
        public string RoomShortName { get; set; } = "";
        public int booking_participant_number { get; set; }
    }

    public class UpcomingCarItem
    {
        public string car_booking_title { get; set; } = "";
        public DateTime car_booking_from { get; set; }
        public DateTime car_booking_to { get; set; }
        public string CarMake { get; set; } = "";
        public string CarModel { get; set; } = "";
        public string CarPlate { get; set; } = "";
        public string? car_booking_reason { get; set; }
    }

    public class ActiveCarTripItem
    {
        public string car_booking_title { get; set; } = "";
        public DateTime car_booking_from { get; set; }
        public DateTime car_booking_to { get; set; }
        public string CarMake { get; set; } = "";
        public string CarModel { get; set; } = "";
        public string CarPlate { get; set; } = "";
        public string emp_id { get; set; } = "";
    }

    public class MaintenanceCarItem
    {
        public string CarMake { get; set; } = "";
        public string CarModel { get; set; } = "";
        public string CarPlate { get; set; } = "";
        public DateOnly? NextMaintenanceDate { get; set; }
        public int DaysUntilMaintenance { get; set; }
    }
}

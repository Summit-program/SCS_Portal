// File: /Models/ExportModels.cs
// Create this file in your Models folder

namespace SCS_Portal.Models
{
    public class DashboardData
    {
        public int TodayRoomBookings { get; set; }
        public int TodayCarBookings { get; set; }
        public int ActiveBookings { get; set; }
        public int PendingApprovals { get; set; }
        public double OccupancyRate { get; set; }
        public double AvgMeetingDuration { get; set; }
        public double CancellationRate { get; set; }
        public double CarUtilizationRate { get; set; }
        public double AvgCarBookingDuration { get; set; }
        public double CarCancellationRate { get; set; }
        public int OccupiedRooms { get; set; }
        public int AvailableRooms { get; set; }
        public int TotalRooms { get; set; }
        public int ReservedRooms { get; set; }
        public int UsedCars { get; set; }
        public int AvailableCars { get; set; }
        public int TotalCars { get; set; }
        public int ReservedCars { get; set; }
        public List<RoomBookingData> RecentRoomBookings { get; set; }
        public List<CarBookingData> RecentCarBookings { get; set; }
    }

    public class RoomBookingData
    {
        public int BookingId { get; set; }
        public string Title { get; set; }
        public string RoomName { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int Participants { get; set; }
        public string Status { get; set; }
    }

    public class CarBookingData
    {
        public int BookingId { get; set; }
        public string Title { get; set; }
        public string CarMake { get; set; }
        public string CarModel { get; set; }
        public string CarPlate { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public string Reason { get; set; }
        public string Status { get; set; }
    }
}
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models;
using SCS_Portal.Models.Enums;
using System;
using System.Diagnostics;
using SCS_Portal.Helpers;

namespace SCS_Portal.Controllers
{
    public class HomeController : BaseController
    {
        private readonly ApplicationDBContext _context;
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IConfiguration _config;

        public HomeController(ApplicationDBContext context, S1DigitalizeDBContext s1context, IConfiguration config) : base(config, context, s1context)
        {
            _context = context;
            _s1context = s1context;
            _config = config;
        }

        public IActionResult Index(string? id)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var employee_id = HttpContext.Session.GetString("employee_id");
            var today = DateTime.Today;
            var yesterday = today.AddDays(-1);
            var lastWeekStart = today.AddDays(-7);
            var last7Days = today.AddDays(-6); // Last 7 days including today
            var last30Days = today.AddDays(-29); // Last 30 days including today

            // Get all data
            var roomBookings = _s1context.TrnBooking.ToList();
            var carBookings = _s1context.TrnCarBooking.ToList();
            var rooms = _s1context.MasMeetingRoom.Where(r => r.meeting_room_isactive).ToList();
            var cars = _s1context.MasCar.Where(c => c.car_isactive).ToList();

            // Get employee data
            var employee = _context.PNT_Person
                .Join(_context.PNM_Dept,
                    emp => emp.deptID,
                    dept => dept.deptID,
                    (emp, dept) => new
                    {
                        Employee = emp,
                        Department = dept
                    })
                .FirstOrDefault(u => u.Employee.PersonCode == employee_id);

            // =========================
            // 1. STATISTICS CARDS (Top 4)
            // =========================

            // Today's Room Bookings
            var todayRoomBookings = roomBookings.Count(b => b.booking_from.Date == today);
            var yesterdayRoomBookings = roomBookings.Count(b => b.booking_from.Date == yesterday);
            var roomBookingTrend = CalculateTrend(todayRoomBookings, yesterdayRoomBookings);

            ViewBag.TodayRoomBookings = todayRoomBookings;
            ViewBag.RoomBookingTrend = roomBookingTrend;
            ViewBag.RoomBookingTrendDirection = roomBookingTrend >= 0 ? "up" : "down";

            // Today's Car Bookings
            var todayCarBookings = carBookings.Count(b => b.car_booking_from.Date == today);
            var yesterdayCarBookings = carBookings.Count(b => b.car_booking_from.Date == yesterday);
            var carBookingTrend = CalculateTrend(todayCarBookings, yesterdayCarBookings);

            ViewBag.TodayCarBookings = todayCarBookings;
            ViewBag.CarBookingTrend = carBookingTrend;
            ViewBag.CarBookingTrendDirection = carBookingTrend >= 0 ? "up" : "down";

            // Total Active Bookings (Currently ongoing)
            var activeRoomBookings = roomBookings.Count(b =>
                b.booking_from <= DateTime.Now &&
                b.booking_to >= DateTime.Now &&
                b.booking_request_status == booking_request_status_type.approved);

            var activeCarBookings = carBookings.Count(b =>
                b.car_booking_from <= DateTime.Now &&
                b.car_booking_to >= DateTime.Now &&
                b.car_booking_request_status == booking_request_status_type.approved);

            ViewBag.ActiveBookings = activeRoomBookings + activeCarBookings;

            // Pending Approvals
            var pendingApprovals = roomBookings.Count(b => b.booking_request_status == booking_request_status_type.pending) +
                                   carBookings.Count(b => b.car_booking_request_status == booking_request_status_type.pending);

            ViewBag.PendingApprovals = pendingApprovals;

            // =========================
            // 2. ROOM AVAILABILITY
            // =========================

            var now = DateTime.Now;
            var currentlyOccupiedRooms = roomBookings
                .Where(b => b.booking_from <= now && b.booking_to >= now &&
                           b.booking_request_status == booking_request_status_type.approved)
                .Select(b => b.meeting_room_id)
                .Distinct()
                .Count();

            var upcomingBookings = roomBookings
                .Where(b => b.booking_from > now && b.booking_from.Date == today &&
                           b.booking_request_status == booking_request_status_type.approved)
                .Select(b => b.meeting_room_id)
                .Distinct()
                .Count();

            var totalRooms = rooms.Count;
            var availableRooms = totalRooms - currentlyOccupiedRooms;

            ViewBag.OccupiedRooms = currentlyOccupiedRooms;
            ViewBag.ReservedRooms = upcomingBookings;
            ViewBag.AvailableRooms = availableRooms;
            ViewBag.TotalRooms = totalRooms;

            // =========================
            // 3. CAR AVAILABILITY
            // =========================

            var currentlyUsedCars = carBookings
                .Where(b => b.car_booking_from <= now && b.car_booking_to >= now &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .Select(b => b.car_id)
                .Distinct()
                .Count();

            var upcomingCarBookings = carBookings
                .Where(b => b.car_booking_from > now && b.car_booking_from.Date == today &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .Select(b => b.car_id)
                .Distinct()
                .Count();

            var totalCars = cars.Count;
            var availableCars = totalCars - currentlyUsedCars;

            ViewBag.UsedCars = currentlyUsedCars;
            ViewBag.ReservedCars = upcomingCarBookings;
            ViewBag.AvailableCars = availableCars;
            ViewBag.TotalCars = totalCars;

            // =========================
            // 4. BOOKING TRENDS (Last 7 Days)
            // =========================

            var last7DaysBookings = new List<object>();
            for (int i = 6; i >= 0; i--)
            {
                var date = today.AddDays(-i);
                var roomCount = roomBookings.Count(b => b.booking_from.Date == date);
                var carCount = carBookings.Count(b => b.car_booking_from.Date == date);

                last7DaysBookings.Add(new
                {
                    Date = date.ToString("MMM dd"),
                    RoomBookings = roomCount,
                    CarBookings = carCount,
                    TotalBookings = roomCount + carCount
                });
            }

            ViewBag.Last7DaysBookings = last7DaysBookings;

            // =========================
            // 5. BOOKING STATUS DISTRIBUTION
            // =========================

            var approvedBookings = roomBookings.Count(b => b.booking_request_status == booking_request_status_type.approved);
            var pendingBookings = roomBookings.Count(b => b.booking_request_status == booking_request_status_type.pending);
            var rejectedBookings = roomBookings.Count(b => b.booking_request_status == booking_request_status_type.rejected);
            var cancelledBookings = roomBookings.Count(b => b.booking_request_status == booking_request_status_type.canceled);

            var totalBookings = roomBookings.Count;

            ViewBag.ApprovedPercentage = totalBookings > 0 ? Math.Round((double)approvedBookings / totalBookings * 100, 1) : 0;
            ViewBag.PendingPercentage = totalBookings > 0 ? Math.Round((double)pendingBookings / totalBookings * 100, 1) : 0;
            ViewBag.RejectedPercentage = totalBookings > 0 ? Math.Round((double)rejectedBookings / totalBookings * 100, 1) : 0;
            ViewBag.CancelledPercentage = totalBookings > 0 ? Math.Round((double)cancelledBookings / totalBookings * 100, 1) : 0;

            // =========================
            // 6. POPULAR ROOMS (Top 5)
            // =========================

            var popularRooms = roomBookings
                .GroupBy(b => b.meeting_room_id)
                .Select(g => new
                {
                    RoomId = g.Key,
                    BookingCount = g.Count()
                })
                .OrderByDescending(r => r.BookingCount)
                .Take(5)
                .Join(rooms,
                    pr => pr.RoomId,
                    r => r.meeting_room_id,
                    (pr, r) => new
                    {
                        RoomName = r.meeting_room_name,
                        RoomShortName = r.meeting_room_shortname,
                        Location = r.meeting_room_location.ToString(),
                        BookingCount = pr.BookingCount,
                        Capacity = r.meeting_room_capacity
                    })
                .ToList();

            ViewBag.PopularRooms = popularRooms;

            // =========================
            // 7. RECENT BOOKINGS (Last 10)
            // =========================

            var recentRoomBookings = roomBookings
                .OrderByDescending(b => b.created_date)
                .Take(10)
                .Join(rooms,
                    b => b.meeting_room_id,
                    r => r.meeting_room_id,
                    (b, r) => new
                    {
                        b.booking_id,
                        b.booking_title,
                        b.booking_from,
                        b.booking_to,
                        b.booking_request_status,
                        b.emp_id,
                        RoomName = r.meeting_room_name,
                        RoomShortName = r.meeting_room_shortname,
                        Location = r.meeting_room_location.ToString(),
                        b.booking_participant_number,
                        b.created_date
                    })
                .ToList();

            ViewBag.RecentBookings = recentRoomBookings;

            // =========================
            // 8. OCCUPANCY RATE (Last 30 Days)
            // =========================

            var totalBookingHours30Days = roomBookings
                .Where(b => b.booking_from >= last30Days && b.booking_request_status == booking_request_status_type.approved)
                .Sum(b => (b.booking_to - b.booking_from).TotalHours);

            var totalAvailableHours30Days = totalRooms * 30 * 24; // Rooms * Days * Hours
            var occupancyRate = totalAvailableHours30Days > 0
                ? Math.Round(totalBookingHours30Days / totalAvailableHours30Days * 100, 1)
                : 0;

            ViewBag.OccupancyRate = occupancyRate;

            // =========================
            // 9. AVERAGE MEETING DURATION
            // =========================

            var avgDuration = roomBookings
                .Where(b => b.booking_request_status == booking_request_status_type.approved)
                .Select(b => (b.booking_to - b.booking_from).TotalHours)
                .DefaultIfEmpty(0)
                .Average();

            ViewBag.AvgMeetingDuration = Math.Round(avgDuration, 1);

            // =========================
            // 10. UPCOMING BOOKINGS TODAY
            // =========================

            var upcomingToday = roomBookings
                .Where(b => b.booking_from.Date == today && b.booking_from > now &&
                           b.booking_request_status == booking_request_status_type.approved)
                .OrderBy(b => b.booking_from)
                .Take(5)
                .Join(rooms,
                    b => b.meeting_room_id,
                    r => r.meeting_room_id,
                    (b, r) => new
                    {
                        b.booking_title,
                        b.booking_from,
                        b.booking_to,
                        RoomName = r.meeting_room_name,
                        RoomShortName = r.meeting_room_shortname,
                        b.booking_participant_number
                    })
                .ToList();

            ViewBag.UpcomingToday = upcomingToday;

            // =========================
            // 11. PEAK HOURS DATA
            // =========================

            var peakHoursData = roomBookings
                .Where(b => b.booking_from >= last7Days && b.booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.booking_from.Hour)
                .Select(g => new
                {
                    Hour = g.Key,
                    Count = g.Count()
                })
                .OrderBy(h => h.Hour)
                .ToList();

            ViewBag.PeakHours = peakHoursData;

            // =========================
            // 12. DEPARTMENT USAGE
            // =========================

            // Load data into memory first
            var employees = _context.PNT_Person.ToList();
            var departments = _context.PNM_Dept.ToList();

            var departmentUsage = roomBookings
                .Where(b => b.booking_request_status == booking_request_status_type.approved)
                .Join(employees,
                    b => b.emp_id.ToString(),  // Convert emp_id to string
                    e => e.PersonCode,          // Join with PersonCode instead of PersonID
                    (b, e) => new { Booking = b, Employee = e })
                .Join(departments,
                    be => be.Employee.deptID,
                    d => d.deptID,
                    (be, d) => new { be.Booking, Department = d })
                .GroupBy(x => new { x.Department.deptID, x.Department.deptName })
                .Select(g => new
                {
                    DepartmentName = g.Key.deptName,
                    BookingCount = g.Count(),
                    TotalHours = g.Sum(x => (x.Booking.booking_to - x.Booking.booking_from).TotalHours)
                })
                .OrderByDescending(d => d.BookingCount)
                .Take(5)
                .ToList();

            ViewBag.DepartmentUsage = departmentUsage;

            // =========================
            // 13. CANCELLATION RATE
            // =========================

            var totalRoomBookings = roomBookings.Count;
            var cancelledRoomBookings = roomBookings.Count(b => b.booking_request_status == booking_request_status_type.canceled);
            var cancellationRate = totalRoomBookings > 0
                ? Math.Round((double)cancelledRoomBookings / totalRoomBookings * 100, 1)
                : 0;

            ViewBag.CancellationRate = cancellationRate;

            // =========================
            // 14. VISITOR TYPE DISTRIBUTION
            // =========================

            var visitorTypeDistribution = roomBookings
                .GroupBy(b => b.booking_visitor_group)
                .Select(g => new
                {
                    VisitorType = g.Key.ToString(),
                    Count = g.Count(),
                    Percentage = Math.Round((double)g.Count() / totalBookings * 100, 1)
                })
                .ToList();

            ViewBag.VisitorTypes = visitorTypeDistribution;

            // =========================
            // 15. CURRENT DATE & TIME
            // =========================

            ViewBag.CurrentDate = today.ToString("dddd, dd MMMM , yyyy", System.Globalization.CultureInfo.InvariantCulture);
            ViewBag.CurrentTime = DateTime.Now.ToString("HH:mm");

            // =========================
            // 1. POPULAR CARS (Top 5)
            // =========================

            var popularCars = carBookings
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.car_id)
                .Select(g => new
                {
                    CarId = g.Key,
                    BookingCount = g.Count(),
                    TotalHours = g.Sum(b => (b.car_booking_to - b.car_booking_from).TotalHours)
                })
                .OrderByDescending(c => c.BookingCount)
                .Take(5)
                .Join(cars,
                    pc => pc.CarId,
                    c => c.car_id,
                    (pc, c) => new
                    {
                        CarMake = c.car_make,
                        CarModel = c.car_model,
                        CarPlate = c.car_license_plate,
                        Category = c.car_category.ToString(),
                        BookingCount = pc.BookingCount,
                        Seats = c.car_seat,
                        TotalHours = pc.TotalHours
                    })
                .ToList();

            ViewBag.PopularCars = popularCars;

            // =========================
            // 2. RECENT CAR BOOKINGS (Last 10)
            // =========================

            var recentCarBookings = carBookings
                .OrderByDescending(b => b.created_date)
                .Take(10)
                .Join(cars,
                    b => b.car_id,
                    c => c.car_id,
                    (b, c) => new
                    {
                        b.car_booking_id,
                        b.car_booking_title,
                        b.car_booking_from,
                        b.car_booking_to,
                        b.car_booking_request_status,
                        b.emp_id,
                        CarMake = c.car_make,
                        CarModel = c.car_model,
                        CarPlate = c.car_license_plate,
                        Category = c.car_category.ToString(),
                        b.car_booking_reason,
                        b.created_date
                    })
                .ToList();

            ViewBag.RecentCarBookings = recentCarBookings;

            // =========================
            // 3. UPCOMING CAR BOOKINGS TODAY
            // =========================

            var upcomingCarsToday = carBookings
                .Where(b => b.car_booking_from.Date == today && b.car_booking_from > now &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .OrderBy(b => b.car_booking_from)
                .Take(5)
                .Join(cars,
                    b => b.car_id,
                    c => c.car_id,
                    (b, c) => new
                    {
                        b.car_booking_title,
                        b.car_booking_from,
                        b.car_booking_to,
                        CarMake = c.car_make,
                        CarModel = c.car_model,
                        CarPlate = c.car_license_plate,
                        b.car_booking_reason
                    })
                .ToList();

            ViewBag.UpcomingCarsToday = upcomingCarsToday;

            // =========================
            // 4. CAR UTILIZATION RATE (Last 30 Days)
            // =========================

            var totalCarBookingHours30Days = carBookings
                .Where(b => b.car_booking_from >= last30Days && b.car_booking_request_status == booking_request_status_type.approved)
                .Sum(b => (b.car_booking_to - b.car_booking_from).TotalHours);

            var totalCarAvailableHours30Days = totalCars * 30 * 24;
            var carUtilizationRate = totalCarAvailableHours30Days > 0
                ? Math.Round(totalCarBookingHours30Days / totalCarAvailableHours30Days * 100, 1)
                : 0;

            ViewBag.CarUtilizationRate = carUtilizationRate;

            // =========================
            // 5. AVERAGE CAR BOOKING DURATION
            // =========================

            var avgCarDuration = carBookings
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved)
                .Select(b => (b.car_booking_to - b.car_booking_from).TotalHours)
                .DefaultIfEmpty(0)
                .Average();

            ViewBag.AvgCarBookingDuration = Math.Round(avgCarDuration, 1);

            // =========================
            // 6. CAR BOOKING CANCELLATION RATE
            // =========================

            var totalCarBookings = carBookings.Count;
            var cancelledCarBookings = carBookings.Count(b => b.car_booking_request_status == booking_request_status_type.canceled);
            var carCancellationRate = totalCarBookings > 0
                ? Math.Round((double)cancelledCarBookings / totalCarBookings * 100, 1)
                : 0;

            ViewBag.CarCancellationRate = carCancellationRate;

            // =========================
            // 7. CAR BOOKING STATUS DISTRIBUTION
            // =========================

            var approvedCarBookings = carBookings.Count(b => b.car_booking_request_status == booking_request_status_type.approved);
            var pendingCarBookings = carBookings.Count(b => b.car_booking_request_status == booking_request_status_type.pending);
            var rejectedCarBookings = carBookings.Count(b => b.car_booking_request_status == booking_request_status_type.rejected);
            var cancelledCarBookingsCount = carBookings.Count(b => b.car_booking_request_status == booking_request_status_type.canceled);

            ViewBag.CarApprovedPercentage = totalCarBookings > 0 ? Math.Round((double)approvedCarBookings / totalCarBookings * 100, 1) : 0;
            ViewBag.CarPendingPercentage = totalCarBookings > 0 ? Math.Round((double)pendingCarBookings / totalCarBookings * 100, 1) : 0;
            ViewBag.CarRejectedPercentage = totalCarBookings > 0 ? Math.Round((double)rejectedCarBookings / totalCarBookings * 100, 1) : 0;
            ViewBag.CarCancelledPercentage = totalCarBookings > 0 ? Math.Round((double)cancelledCarBookingsCount / totalCarBookings * 100, 1) : 0;

            // =========================
            // 8. DEPARTMENT CAR USAGE
            // =========================

            var departmentCarUsage = carBookings
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved)
                .Join(employees,
                    b => b.emp_id.ToString(),
                    e => e.PersonCode,
                    (b, e) => new { Booking = b, Employee = e })
                .Join(departments,
                    be => be.Employee.deptID,
                    d => d.deptID,
                    (be, d) => new { be.Booking, Department = d })
                .GroupBy(x => new { x.Department.deptID, x.Department.deptName })
                .Select(g => new
                {
                    DepartmentName = g.Key.deptName,
                    BookingCount = g.Count(),
                    TotalHours = g.Sum(x => (x.Booking.car_booking_to - x.Booking.car_booking_from).TotalHours)
                })
                .OrderByDescending(d => d.BookingCount)
                .Take(5)
                .ToList();

            ViewBag.DepartmentCarUsage = departmentCarUsage;

            // =========================
            // 9. CAR CATEGORY DISTRIBUTION
            // =========================

            var carCategoryDistribution = carBookings
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved)
                .Join(cars,
                    b => b.car_id,
                    c => c.car_id,
                    (b, c) => new { Booking = b, Car = c })
                .GroupBy(x => x.Car.car_category)
                .Select(g => new
                {
                    Category = g.Key.ToString(),
                    Count = g.Count(),
                    Percentage = totalCarBookings > 0 ? Math.Round((double)g.Count() / totalCarBookings * 100, 1) : 0
                })
                .OrderByDescending(c => c.Count)
                .ToList();

            ViewBag.CarCategoryDistribution = carCategoryDistribution;

            // =========================
            // 10. MILEAGE STATISTICS (For returned cars)
            // =========================

            var returnedBookings = carBookings
                .Where(b => b.car_returned_date != null &&
                            b.car_mileage_after > 0 &&
                            b.car_mileage_before > 0)
                .ToList();

            var totalMileageDriven = returnedBookings.Sum(b => b.car_mileage_after - b.car_mileage_before);
            var avgMileagePerTrip = returnedBookings.Any()
                ? Math.Round(returnedBookings.Average(b => b.car_mileage_after - b.car_mileage_before), 1)
                : 0;

            ViewBag.TotalMileageDriven = totalMileageDriven;
            ViewBag.AvgMileagePerTrip = avgMileagePerTrip;
            ViewBag.TotalReturnedBookings = returnedBookings.Count;

            // =========================
            // 11. CARS NEEDING MAINTENANCE (Next 30 days)
            // =========================

            var maintenanceDueDate = DateOnly.FromDateTime(today.AddDays(30));
            var carsNeedingMaintenance = cars
                .Where(c => c.car_isactive &&
                            c.car_next_maintenance.HasValue &&
                            c.car_next_maintenance.Value <= maintenanceDueDate)
                .Select(c => new
                {
                    CarMake = c.car_make,
                    CarModel = c.car_model,
                    CarPlate = c.car_license_plate,
                    NextMaintenanceDate = c.car_next_maintenance,
                    DaysUntilMaintenance = (c.car_next_maintenance.Value.ToDateTime(TimeOnly.MinValue) - today).Days
                })
                .OrderBy(c => c.NextMaintenanceDate)
                .ToList();

            ViewBag.CarsNeedingMaintenance = carsNeedingMaintenance;

            // =========================
            // 12. PEAK CAR BOOKING HOURS (Last 7 Days)
            // =========================

            var peakCarHoursData = carBookings
                .Where(b => b.car_booking_from >= last7Days && b.car_booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.car_booking_from.Hour)
                .Select(g => new
                {
                    Hour = g.Key,
                    Count = g.Count()
                })
                .OrderBy(h => h.Hour)
                .ToList();

            ViewBag.PeakCarHours = peakCarHoursData;

            // =========================
            // 13. ACTIVE CAR TRIPS NOW
            // =========================

            var activeCarTrips = carBookings
                .Where(b => b.car_booking_from <= now &&
                            b.car_booking_to >= now &&
                            b.car_booking_request_status == booking_request_status_type.approved)
                .Join(cars,
                    b => b.car_id,
                    c => c.car_id,
                    (b, c) => new
                    {
                        b.car_booking_title,
                        b.car_booking_from,
                        b.car_booking_to,
                        CarMake = c.car_make,
                        CarModel = c.car_model,
                        CarPlate = c.car_license_plate,
                        b.emp_id
                    })
                .ToList();

            ViewBag.ActiveCarTrips = activeCarTrips;

            return View();
        }

        [HttpGet]
        public IActionResult DownloadExcel() 
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var dashboardData = GetDashboardData();
            var excelBytes = ExportToExcel.GenerateDashboardExcel(dashboardData);

            var fileName = $"Dashboard_Report_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        // Helper method to collect all dashboard data
        private DashboardData GetDashboardData()
        {
            var today = DateTime.Today;
            var yesterday = today.AddDays(-1);
            var last30Days = today.AddDays(-29);
            var now = DateTime.Now;

            // Get all data
            var roomBookings = _s1context.TrnBooking.ToList();
            var carBookings = _s1context.TrnCarBooking.ToList();
            var rooms = _s1context.MasMeetingRoom.Where(r => r.meeting_room_isactive).ToList();
            var cars = _s1context.MasCar.Where(c => c.car_isactive).ToList();

            // Calculate statistics
            var todayRoomBookings = roomBookings.Count(b => b.booking_from.Date == today);
            var todayCarBookings = carBookings.Count(b => b.car_booking_from.Date == today);

            var activeRoomBookings = roomBookings.Count(b =>
                b.booking_from <= now &&
                b.booking_to >= now &&
                b.booking_request_status == booking_request_status_type.approved);

            var activeCarBookings = carBookings.Count(b =>
                b.car_booking_from <= now &&
                b.car_booking_to >= now &&
                b.car_booking_request_status == booking_request_status_type.approved);

            var pendingApprovals = roomBookings.Count(b => b.booking_request_status == booking_request_status_type.pending) +
                                   carBookings.Count(b => b.car_booking_request_status == booking_request_status_type.pending);

            // Room availability
            var currentlyOccupiedRooms = roomBookings
                .Where(b => b.booking_from <= now && b.booking_to >= now &&
                           b.booking_request_status == booking_request_status_type.approved)
                .Select(b => b.meeting_room_id)
                .Distinct()
                .Count();

            var upcomingBookings = roomBookings
                .Where(b => b.booking_from > now && b.booking_from.Date == today &&
                           b.booking_request_status == booking_request_status_type.approved)
                .Select(b => b.meeting_room_id)
                .Distinct()
                .Count();

            var totalRooms = rooms.Count;
            var availableRooms = totalRooms - currentlyOccupiedRooms;

            // Car availability
            var currentlyUsedCars = carBookings
                .Where(b => b.car_booking_from <= now && b.car_booking_to >= now &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .Select(b => b.car_id)
                .Distinct()
                .Count();

            var upcomingCarBookings = carBookings
                .Where(b => b.car_booking_from > now && b.car_booking_from.Date == today &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .Select(b => b.car_id)
                .Distinct()
                .Count();

            var totalCars = cars.Count;
            var availableCars = totalCars - currentlyUsedCars;

            // KPI calculations
            var totalBookingHours30Days = roomBookings
                .Where(b => b.booking_from >= last30Days && b.booking_request_status == booking_request_status_type.approved)
                .Sum(b => (b.booking_to - b.booking_from).TotalHours);

            var totalAvailableHours30Days = totalRooms * 30 * 24;
            var occupancyRate = totalAvailableHours30Days > 0
                ? Math.Round(totalBookingHours30Days / totalAvailableHours30Days * 100, 1)
                : 0;

            var avgDuration = roomBookings
                .Where(b => b.booking_request_status == booking_request_status_type.approved)
                .Select(b => (b.booking_to - b.booking_from).TotalHours)
                .DefaultIfEmpty(0)
                .Average();

            var totalRoomBookings = roomBookings.Count;
            var cancelledRoomBookings = roomBookings.Count(b => b.booking_request_status == booking_request_status_type.canceled);
            var cancellationRate = totalRoomBookings > 0
                ? Math.Round((double)cancelledRoomBookings / totalRoomBookings * 100, 1)
                : 0;

            var totalCarBookingHours30Days = carBookings
                .Where(b => b.car_booking_from >= last30Days && b.car_booking_request_status == booking_request_status_type.approved)
                .Sum(b => (b.car_booking_to - b.car_booking_from).TotalHours);

            var totalCarAvailableHours30Days = totalCars * 30 * 24;
            var carUtilizationRate = totalCarAvailableHours30Days > 0
                ? Math.Round(totalCarBookingHours30Days / totalCarAvailableHours30Days * 100, 1)
                : 0;

            var avgCarDuration = carBookings
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved)
                .Select(b => (b.car_booking_to - b.car_booking_from).TotalHours)
                .DefaultIfEmpty(0)
                .Average();

            var totalCarBookings = carBookings.Count;
            var cancelledCarBookings = carBookings.Count(b => b.car_booking_request_status == booking_request_status_type.canceled);
            var carCancellationRate = totalCarBookings > 0
                ? Math.Round((double)cancelledCarBookings / totalCarBookings * 100, 1)
                : 0;

            // Recent room bookings
            var recentRoomBookings = roomBookings
                .OrderByDescending(b => b.created_date)
                .Take(50)
                .Join(rooms,
                    b => b.meeting_room_id,
                    r => r.meeting_room_id,
                    (b, r) => new RoomBookingData
                    {
                        BookingId = b.booking_id,
                        Title = b.booking_title,
                        RoomName = r.meeting_room_name,
                        FromDate = b.booking_from,
                        ToDate = b.booking_to,
                        Participants = b.booking_participant_number,
                        Status = b.booking_request_status.ToString()
                    })
                .ToList();

            // Recent car bookings
            var recentCarBookings = carBookings
                .OrderByDescending(b => b.created_date)
                .Take(50)
                .Join(cars,
                    b => b.car_id,
                    c => c.car_id,
                    (b, c) => new CarBookingData
                    {
                        BookingId = b.car_booking_id,
                        Title = b.car_booking_title,
                        CarMake = c.car_make,
                        CarModel = c.car_model,
                        CarPlate = c.car_license_plate,
                        FromDate = b.car_booking_from,
                        ToDate = b.car_booking_to,
                        Reason = b.car_booking_reason,
                        Status = b.car_booking_request_status.ToString()
                    })
                .ToList();

            return new DashboardData
            {
                TodayRoomBookings = todayRoomBookings,
                TodayCarBookings = todayCarBookings,
                ActiveBookings = activeRoomBookings + activeCarBookings,
                PendingApprovals = pendingApprovals,
                OccupancyRate = occupancyRate,
                AvgMeetingDuration = Math.Round(avgDuration, 1),
                CancellationRate = cancellationRate,
                CarUtilizationRate = carUtilizationRate,
                AvgCarBookingDuration = Math.Round(avgCarDuration, 1),
                CarCancellationRate = carCancellationRate,
                OccupiedRooms = currentlyOccupiedRooms,
                AvailableRooms = availableRooms,
                TotalRooms = totalRooms,
                ReservedRooms = upcomingBookings,
                UsedCars = currentlyUsedCars,
                AvailableCars = availableCars,
                TotalCars = totalCars,
                ReservedCars = upcomingCarBookings,
                RecentRoomBookings = recentRoomBookings,
                RecentCarBookings = recentCarBookings
            };
        }

        // Helper method to calculate trend percentage
        private double CalculateTrend(int current, int previous)
        {
            if (previous == 0) return current > 0 ? 100 : 0;
            return Math.Round(((double)(current - previous) / previous) * 100, 2);
        }


        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult TestDB()
        {
            try
            {
                bool sqlConnected = _context.Database.CanConnect();
                bool pgConnected = _s1context.Database.CanConnect();

                return Content(
                    $"SQL Server: {(sqlConnected ? "Connected" : "Failed")} | " +
                    $"Postgres: {(pgConnected ? "Connected" : "Failed")}"
                );
            }
            catch (Exception ex)
            {
                return Content($"Error checking DB connections: {ex.Message}");
            }
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
        public IActionResult Login()
        {
            // Check if user already has a session
            var sessionEmployeeId = HttpContext.Session.GetString("employee_id");
            if (!string.IsNullOrEmpty(sessionEmployeeId))
            {
                // User is already logged in via session
                return RedirectToAction("Index", "Home");
            }

            // Check for Remember Me cookie
            if (HttpContext.Request.Cookies.TryGetValue("employee_id", out var cookieEmployeeId))
            {
                // Verify the employee still exists in database
                var employee = _context.PNT_Person.FirstOrDefault(e => e.PersonCode == cookieEmployeeId);
                if (employee != null)
                {
                    // Restore session from cookie
                    HttpContext.Session.SetString("employee_id", cookieEmployeeId);
                    // Redirect to home
                    return RedirectToAction("Index", "Home");
                }
                else
                {
                    // Employee not found, delete invalid cookie
                    Response.Cookies.Delete("employee_id");
                }
            }

            ViewBag.activeList = "active";
            return View();
        }

        public IActionResult Logout()
        {
            HttpContext.Session.SetString("employee_id", "");

            // Clear Remember Me cookie
            if (HttpContext.Request.Cookies.ContainsKey("employee_id"))
            {
                Response.Cookies.Delete("employee_id");
            }

            return RedirectToAction("Login", "Home");
        }

        [HttpPost]
        public IActionResult LoginSubmit(string empID, string password, bool rememberMe = false)
        {
            if (string.IsNullOrEmpty(empID) || string.IsNullOrEmpty(password))
            {
                return Json(new { success = false, message = "Username or password cannot be empty" });
            }

            var user = _context.PNT_Person.FirstOrDefault(u => u.PersonCode == empID);

            if (user == null)
            {
                return Json(new { success = false, message = "User not found or inactive" });
            }

            var userPassword = _context.ADM_UserPws.FirstOrDefault(p => p.PersonID == user.PersonID);

            if (userPassword == null)
            {
                return Json(new { success = false, message = "Password not found" });
            }

            if (userPassword.Pws != password)
            {
                return Json(new { success = false, message = "Invalid password" });
            }

            HttpContext.Session.SetString("employee_id", user.PersonCode);

            // If Remember Me is checked, set a persistent cookie
            if (rememberMe)
            {
                var cookieOptions = new CookieOptions
                {
                    Expires = DateTimeOffset.Now.AddDays(30),
                    HttpOnly = true,
                    Secure = HttpContext.Request.IsHttps,
                    SameSite = SameSiteMode.Lax
                };
                Response.Cookies.Append("employee_id", user.PersonCode, cookieOptions);
            }

            return Json(new { success = true, employee_id = user.PersonCode });
        }

        [HttpGet]
        public async Task<IActionResult> Photo(string empId)
        {
            var photo = await _context.PNT_Person
                .Where(e => e.PersonCode == empId)
                .Select(e => e.PersonPic)
                .FirstOrDefaultAsync();


            if (photo == null || photo.Length == 0)
                return NotFound("No photo");

            var contentType = DetectImageContentType(photo);
            return File(photo, contentType);
        }

        private static string DetectImageContentType(byte[] bytes)
        {
            if (bytes.Length >= 4 &&
                bytes[0] == 0xFF && bytes[1] == 0xD8) return "image/jpeg";           // JPEG
            if (bytes.Length >= 8 &&
                bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return "image/png"; // PNG
            if (bytes.Length >= 6 &&
                bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46) return "image/gif"; // GIF
            if (bytes.Length >= 2 &&
                bytes[0] == 0x42 && bytes[1] == 0x4D) return "image/bmp";            // BMP
            return "application/octet-stream";
        }
       
    }


}
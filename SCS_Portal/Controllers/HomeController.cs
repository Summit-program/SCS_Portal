using Microsoft.AspNetCore.DataProtection;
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

        public async Task<IActionResult> Index(string? id, int period = 30)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var employee_id = HttpContext.Session.GetString("employee_id");
            var today = DateTime.Today;
            var yesterday = today.AddDays(-1);
            var now = DateTime.Now;

            // Period selection (7, 30, or 90 days)
            period = period switch { 7 => 7, 90 => 90, _ => 30 };
            var periodStart = today.AddDays(-(period - 1));
            ViewBag.SelectedPeriod = period;

            // ========================================
            // OPTIMIZED: Query only what we need from DB
            // ========================================

            // Get counts for master data (cached - small tables)
            var totalRooms = await _s1context.MasMeetingRoom.CountAsync(r => r.meeting_room_isactive);
            var totalCars = await _s1context.MasCar.CountAsync(c => c.car_isactive);

            // Room bookings queryable (no execution yet)
            var roomBookingsQuery = _s1context.TrnBooking.AsNoTracking();
            var carBookingsQuery = _s1context.TrnCarBooking.AsNoTracking();

            // =========================
            // 1. STATISTICS CARDS (Top 4) - DB Level Counts
            // =========================

            var todayStart = today;
            var todayEnd = today.AddDays(1);
            var yesterdayStart = yesterday;
            var yesterdayEnd = today;

            // Today's Room Bookings (DB count) - only approved
            var todayRoomBookings = await roomBookingsQuery.CountAsync(b =>
                b.booking_from >= todayStart && b.booking_from < todayEnd &&
                b.booking_request_status == booking_request_status_type.approved);
            var yesterdayRoomBookings = await roomBookingsQuery.CountAsync(b =>
                b.booking_from >= yesterdayStart && b.booking_from < yesterdayEnd &&
                b.booking_request_status == booking_request_status_type.approved);
            var roomBookingTrend = CalculateTrend(todayRoomBookings, yesterdayRoomBookings);

            ViewBag.TodayRoomBookings = todayRoomBookings;
            ViewBag.RoomBookingTrend = roomBookingTrend;
            ViewBag.RoomBookingTrendDirection = roomBookingTrend >= 0 ? "up" : "down";

            // Today's Car Bookings (DB count) - only approved
            var todayCarBookings = await carBookingsQuery.CountAsync(b =>
                b.car_booking_from >= todayStart && b.car_booking_from < todayEnd &&
                b.car_booking_request_status == booking_request_status_type.approved);
            var yesterdayCarBookings = await carBookingsQuery.CountAsync(b =>
                b.car_booking_from >= yesterdayStart && b.car_booking_from < yesterdayEnd &&
                b.car_booking_request_status == booking_request_status_type.approved);
            var carBookingTrend = CalculateTrend(todayCarBookings, yesterdayCarBookings);

            ViewBag.TodayCarBookings = todayCarBookings;
            ViewBag.CarBookingTrend = carBookingTrend;
            ViewBag.CarBookingTrendDirection = carBookingTrend >= 0 ? "up" : "down";

            // Active Bookings (DB count)
            var activeRoomBookings = await roomBookingsQuery.CountAsync(b =>
                b.booking_from <= now && b.booking_to >= now &&
                b.booking_request_status == booking_request_status_type.approved);

            var activeCarBookings = await carBookingsQuery.CountAsync(b =>
                b.car_booking_from <= now && b.car_booking_to >= now &&
                b.car_booking_request_status == booking_request_status_type.approved);

            ViewBag.ActiveBookings = activeRoomBookings + activeCarBookings;

            // Pending Approvals (DB count)
            var pendingRoomApprovals = await roomBookingsQuery.CountAsync(b => b.booking_request_status == booking_request_status_type.pending);
            var pendingCarApprovals = await carBookingsQuery.CountAsync(b => b.car_booking_request_status == booking_request_status_type.pending);
            ViewBag.PendingApprovals = pendingRoomApprovals + pendingCarApprovals;

            // =========================
            // 2. ROOM AVAILABILITY (DB Level)
            // =========================

            var currentlyOccupiedRooms = await roomBookingsQuery
                .Where(b => b.booking_from <= now && b.booking_to >= now &&
                           b.booking_request_status == booking_request_status_type.approved)
                .Select(b => b.meeting_room_id)
                .Distinct()
                .CountAsync();

            var upcomingRoomBookings = await roomBookingsQuery
                .Where(b => b.booking_from > now && b.booking_from < todayEnd &&
                           b.booking_request_status == booking_request_status_type.approved)
                .Select(b => b.meeting_room_id)
                .Distinct()
                .CountAsync();

            var availableRooms = totalRooms - currentlyOccupiedRooms;

            ViewBag.OccupiedRooms = currentlyOccupiedRooms;
            ViewBag.ReservedRooms = upcomingRoomBookings;
            ViewBag.AvailableRooms = availableRooms;
            ViewBag.TotalRooms = totalRooms;

            // =========================
            // 3. CAR AVAILABILITY (DB Level)
            // =========================

            var currentlyUsedCars = await carBookingsQuery
                .Where(b => b.car_booking_from <= now && b.car_booking_to >= now &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .Select(b => b.car_id)
                .Distinct()
                .CountAsync();

            var upcomingCarBookings = await carBookingsQuery
                .Where(b => b.car_booking_from > now && b.car_booking_from < todayEnd &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .Select(b => b.car_id)
                .Distinct()
                .CountAsync();

            var availableCars = totalCars - currentlyUsedCars;

            ViewBag.UsedCars = currentlyUsedCars;
            ViewBag.ReservedCars = upcomingCarBookings;
            ViewBag.AvailableCars = availableCars;
            ViewBag.TotalCars = totalCars;

            // =========================
            // 4. BOOKING TRENDS (Dynamic Period) - Single DB Query
            // =========================

            var periodTrendsRoom = await roomBookingsQuery
                .Where(b => b.booking_from >= periodStart && b.booking_from < todayEnd &&
                           b.booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.booking_from.Date)
                .Select(g => new { Date = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Date, x => x.Count);

            var periodTrendsCar = await carBookingsQuery
                .Where(b => b.car_booking_from >= periodStart && b.car_booking_from < todayEnd &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.car_booking_from.Date)
                .Select(g => new { Date = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Date, x => x.Count);

            var periodBookings = new List<object>();
            for (int i = period - 1; i >= 0; i--)
            {
                var date = today.AddDays(-i);
                periodTrendsRoom.TryGetValue(date, out var roomCount);
                periodTrendsCar.TryGetValue(date, out var carCount);

                periodBookings.Add(new
                {
                    date = period <= 7 ? date.ToString("MMM dd") : date.ToString("MM/dd"),
                    roomBookings = roomCount,
                    carBookings = carCount,
                    totalBookings = roomCount + carCount
                });
            }

            ViewBag.Last7DaysBookings = periodBookings;

            // =========================
            // 5. BOOKING STATUS DISTRIBUTION (DB Counts)
            // =========================

            var approvedBookings = await roomBookingsQuery.CountAsync(b => b.booking_request_status == booking_request_status_type.approved);
            var pendingBookings = await roomBookingsQuery.CountAsync(b => b.booking_request_status == booking_request_status_type.pending);
            var rejectedBookings = await roomBookingsQuery.CountAsync(b => b.booking_request_status == booking_request_status_type.rejected);
            var cancelledBookings = await roomBookingsQuery.CountAsync(b => b.booking_request_status == booking_request_status_type.canceled);

            var totalBookings = approvedBookings + pendingBookings + rejectedBookings + cancelledBookings;

            ViewBag.ApprovedPercentage = totalBookings > 0 ? Math.Round((double)approvedBookings / totalBookings * 100, 1) : 0;
            ViewBag.PendingPercentage = totalBookings > 0 ? Math.Round((double)pendingBookings / totalBookings * 100, 1) : 0;
            ViewBag.RejectedPercentage = totalBookings > 0 ? Math.Round((double)rejectedBookings / totalBookings * 100, 1) : 0;
            ViewBag.CancelledPercentage = totalBookings > 0 ? Math.Round((double)cancelledBookings / totalBookings * 100, 1) : 0;

            // =========================
            // 6. POPULAR ROOMS (Top 5) - DB Level
            // =========================

            var popularRooms = await roomBookingsQuery
                .Where(b => b.booking_from >= periodStart &&
                           b.booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.meeting_room_id)
                .Select(g => new { RoomId = g.Key, BookingCount = g.Count() })
                .OrderByDescending(r => r.BookingCount)
                .Take(5)
                .Join(_s1context.MasMeetingRoom,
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
                .ToListAsync();

            ViewBag.PopularRooms = popularRooms;

            // =========================
            // 7. RECENT BOOKINGS (Last 10) - DB Level
            // =========================

            var recentRoomBookings = await roomBookingsQuery
                .OrderByDescending(b => b.created_date)
                .Take(10)
                .Join(_s1context.MasMeetingRoom,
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
                .ToListAsync();

            ViewBag.RecentBookings = recentRoomBookings;

            // =========================
            // 8. OCCUPANCY RATE - Using period data
            // =========================

            var periodApprovedBookings = await roomBookingsQuery
                .Where(b => b.booking_from >= periodStart && b.booking_request_status == booking_request_status_type.approved)
                .Select(b => new { b.booking_from, b.booking_to })
                .ToListAsync();

            var totalBookingHoursPeriod = periodApprovedBookings.Sum(b => (b.booking_to - b.booking_from).TotalHours);
            var workingHoursPerDay = 10;
            var totalAvailableHoursPeriod = totalRooms * period * workingHoursPerDay;
            var occupancyRate = totalAvailableHoursPeriod > 0
                ? Math.Round(totalBookingHoursPeriod / totalAvailableHoursPeriod * 100, 1)
                : 0;

            ViewBag.OccupancyRate = Math.Min(occupancyRate, 100);

            // =========================
            // 9. AVERAGE MEETING DURATION
            // =========================

            var avgDuration = periodApprovedBookings.Any()
                ? periodApprovedBookings.Average(b => (b.booking_to - b.booking_from).TotalHours)
                : 0;

            ViewBag.AvgMeetingDuration = Math.Round(avgDuration, 1);

            // =========================
            // 10. UPCOMING BOOKINGS TODAY - DB Level
            // =========================

            var upcomingToday = await roomBookingsQuery
                .Where(b => b.booking_from >= now && b.booking_from < todayEnd &&
                           b.booking_request_status == booking_request_status_type.approved)
                .OrderBy(b => b.booking_from)
                .Take(5)
                .Join(_s1context.MasMeetingRoom,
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
                .ToListAsync();

            ViewBag.UpcomingToday = upcomingToday;

            // =========================
            // 11. PEAK HOURS DATA - DB Level
            // =========================

            var peakHoursData = await roomBookingsQuery
                .Where(b => b.booking_from >= periodStart && b.booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.booking_from.Hour)
                .Select(g => new { Hour = g.Key, Count = g.Count() })
                .OrderBy(h => h.Hour)
                .ToListAsync();

            ViewBag.PeakHours = peakHoursData;

            // =========================
            // 11.1 PEAK HOURS HEATMAP (Day x Hour Matrix) - DB Level
            // =========================

            var heatmapRawData = await roomBookingsQuery
                .Where(b => b.booking_from >= periodStart && b.booking_request_status == booking_request_status_type.approved)
                .Select(b => new { DayOfWeek = (int)b.booking_from.DayOfWeek, Hour = b.booking_from.Hour })
                .ToListAsync();

            var heatmapData = new int[7, 24];
            foreach (var item in heatmapRawData)
            {
                heatmapData[item.DayOfWeek, item.Hour]++;
            }

            var heatmapList = new List<object>();
            var dayNames = new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
            for (int day = 0; day < 7; day++)
            {
                for (int hour = 0; hour < 24; hour++)
                {
                    if (heatmapData[day, hour] > 0)
                    {
                        heatmapList.Add(new { day = dayNames[day], hour, count = heatmapData[day, hour] });
                    }
                }
            }
            ViewBag.PeakHoursHeatmap = heatmapList;

            // =========================
            // 11.2 BOOKING LEAD TIME - Using already fetched data
            // =========================

            // Fetch lead time data for rooms
            var roomLeadTimeData = await roomBookingsQuery
                .Where(b => b.booking_request_status == booking_request_status_type.approved && b.booking_from >= periodStart)
                .Select(b => new { b.booking_from, b.created_date })
                .ToListAsync();

            var roomLeadTimes = roomLeadTimeData
                .Where(b => b.created_date != default)
                .Select(b => (b.booking_from - b.created_date).TotalHours)
                .Where(h => h > 0)
                .ToList();

            var avgRoomLeadTime = roomLeadTimes.Any() ? Math.Round(roomLeadTimes.Average(), 1) : 0;
            ViewBag.AvgRoomLeadTimeHours = avgRoomLeadTime;
            ViewBag.AvgRoomLeadTimeDays = Math.Round(avgRoomLeadTime / 24, 1);

            // Fetch lead time data for cars
            var carLeadTimeData = await carBookingsQuery
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved && b.car_booking_from >= periodStart)
                .Select(b => new { b.car_booking_from, b.created_date })
                .ToListAsync();

            var carLeadTimes = carLeadTimeData
                .Where(b => b.created_date != default)
                .Select(b => (b.car_booking_from - b.created_date).TotalHours)
                .Where(h => h > 0)
                .ToList();

            var avgCarLeadTime = carLeadTimes.Any() ? Math.Round(carLeadTimes.Average(), 1) : 0;
            ViewBag.AvgCarLeadTimeHours = avgCarLeadTime;
            ViewBag.AvgCarLeadTimeDays = Math.Round(avgCarLeadTime / 24, 1);

            // =========================
            // 11.3 LAST-MINUTE BOOKINGS (< 2 hours advance)
            // =========================

            var lastMinuteRoomBookings = roomLeadTimeData
                .Count(b => b.created_date != default &&
                           (b.booking_from - b.created_date).TotalHours < 2 &&
                           (b.booking_from - b.created_date).TotalHours >= 0);

            var totalPeriodRoomBookings = roomLeadTimeData.Count;
            var lastMinuteRoomRate = totalPeriodRoomBookings > 0
                ? Math.Round((double)lastMinuteRoomBookings / totalPeriodRoomBookings * 100, 1)
                : 0;

            ViewBag.LastMinuteRoomBookings = lastMinuteRoomBookings;
            ViewBag.LastMinuteRoomRate = lastMinuteRoomRate;

            var lastMinuteCarBookings = carLeadTimeData
                .Count(b => b.created_date != default &&
                           (b.car_booking_from - b.created_date).TotalHours < 2 &&
                           (b.car_booking_from - b.created_date).TotalHours >= 0);

            var totalPeriodCarBookings = carLeadTimeData.Count;
            var lastMinuteCarRate = totalPeriodCarBookings > 0
                ? Math.Round((double)lastMinuteCarBookings / totalPeriodCarBookings * 100, 1)
                : 0;

            ViewBag.LastMinuteCarBookings = lastMinuteCarBookings;
            ViewBag.LastMinuteCarRate = lastMinuteCarRate;

            // =========================
            // 11.4 ROOM TURNOVER RATE (Avg bookings per room per day)
            // =========================

            var roomTurnoverRate = totalRooms > 0 && period > 0
                ? Math.Round((double)totalPeriodRoomBookings / (totalRooms * period), 2)
                : 0;
            ViewBag.RoomTurnoverRate = roomTurnoverRate;

            var carTurnoverRate = totalCars > 0 && period > 0
                ? Math.Round((double)totalPeriodCarBookings / (totalCars * period), 2)
                : 0;
            ViewBag.CarTurnoverRate = carTurnoverRate;

            // =========================
            // 11.5 PERIOD-BASED OCCUPANCY RATE - Use periodApprovedBookings calculated earlier
            // =========================

            ViewBag.OccupancyRatePeriod = ViewBag.OccupancyRate; // Already calculated above

            // Car utilization - fetch car period data
            var carPeriodApprovedBookings = await carBookingsQuery
                .Where(b => b.car_booking_from >= periodStart && b.car_booking_request_status == booking_request_status_type.approved)
                .Select(b => new { b.car_booking_from, b.car_booking_to })
                .ToListAsync();

            var totalCarBookingHoursPeriod = carPeriodApprovedBookings.Sum(b => (b.car_booking_to - b.car_booking_from).TotalHours);
            var totalCarAvailableHoursPeriod = totalCars * period * workingHoursPerDay;
            var carUtilizationRatePeriod = totalCarAvailableHoursPeriod > 0
                ? Math.Round(totalCarBookingHoursPeriod / totalCarAvailableHoursPeriod * 100, 1)
                : 0;

            ViewBag.CarUtilizationRatePeriod = Math.Min(carUtilizationRatePeriod, 100);

            // =========================
            // 12. DEPARTMENT USAGE - Simplified query
            // =========================

            var departmentUsage = await roomBookingsQuery
                .Where(b => b.booking_request_status == booking_request_status_type.approved && b.booking_from >= periodStart)
                .GroupBy(b => b.emp_id)
                .Select(g => new { EmpId = g.Key, BookingCount = g.Count() })
                .OrderByDescending(d => d.BookingCount)
                .Take(10)
                .ToListAsync();

            // Join with employee/department data in memory (small result set)
            var empIds = departmentUsage.Select(d => d.EmpId.ToString()).ToList();
            var empDepts = await _context.PNT_Person
                .Where(e => empIds.Contains(e.PersonCode))
                .Join(_context.PNM_Dept, e => e.deptID, d => d.deptID, (e, d) => new { e.PersonCode, d.deptName })
                .ToListAsync();

            var deptUsageGrouped = departmentUsage
                .Join(empDepts, d => d.EmpId.ToString(), e => e.PersonCode, (d, e) => new { e.deptName, d.BookingCount })
                .GroupBy(x => x.deptName)
                .Select(g => new { DepartmentName = g.Key, BookingCount = g.Sum(x => x.BookingCount), TotalHours = 0.0 })
                .OrderByDescending(d => d.BookingCount)
                .Take(5)
                .ToList();

            ViewBag.DepartmentUsage = deptUsageGrouped;

            // =========================
            // 13. CANCELLATION RATE - Already have counts from status distribution
            // =========================

            ViewBag.CancellationRate = ViewBag.CancelledPercentage;

            // =========================
            // 14. VISITOR TYPE DISTRIBUTION - DB Level
            // =========================

            var visitorTypeDistribution = await roomBookingsQuery
                .Where(b => b.booking_from >= periodStart &&
                           b.booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.booking_visitor_group)
                .Select(g => new { VisitorType = g.Key.ToString(), Count = g.Count() })
                .ToListAsync();

            var visitorTotal = visitorTypeDistribution.Sum(v => v.Count);
            var visitorTypesResult = visitorTypeDistribution.Select(v => new
            {
                v.VisitorType,
                v.Count,
                Percentage = visitorTotal > 0 ? Math.Round((double)v.Count / visitorTotal * 100, 1) : 0
            }).ToList();

            ViewBag.VisitorTypes = visitorTypesResult;

            // =========================
            // 15. CURRENT DATE & TIME
            // =========================

            ViewBag.CurrentDate = today.ToString("dddd, dd MMMM , yyyy", System.Globalization.CultureInfo.InvariantCulture);
            ViewBag.CurrentTime = DateTime.Now.ToString("HH:mm");

            // =========================
            // CAR SECTION - POPULAR CARS (Top 5) - DB Level
            // =========================

            var popularCars = await carBookingsQuery
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved && b.car_booking_from >= periodStart)
                .GroupBy(b => b.car_id)
                .Select(g => new { CarId = g.Key, BookingCount = g.Count() })
                .OrderByDescending(c => c.BookingCount)
                .Take(5)
                .Join(_s1context.MasCar,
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
                        TotalHours = 0.0
                    })
                .ToListAsync();

            ViewBag.PopularCars = popularCars;

            // =========================
            // RECENT CAR BOOKINGS (Last 10) - DB Level
            // =========================

            var recentCarBookings = await carBookingsQuery
                .OrderByDescending(b => b.created_date)
                .Take(10)
                .Join(_s1context.MasCar,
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
                .ToListAsync();

            ViewBag.RecentCarBookings = recentCarBookings;

            // =========================
            // UPCOMING CAR BOOKINGS TODAY - DB Level
            // =========================

            var upcomingCarsToday = await carBookingsQuery
                .Where(b => b.car_booking_from >= now && b.car_booking_from < todayEnd &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .OrderBy(b => b.car_booking_from)
                .Take(5)
                .Join(_s1context.MasCar,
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
                .ToListAsync();

            ViewBag.UpcomingCarsToday = upcomingCarsToday;

            // =========================
            // CAR UTILIZATION RATE - Use period data already fetched
            // =========================

            ViewBag.CarUtilizationRate = ViewBag.CarUtilizationRatePeriod;

            // =========================
            // AVERAGE CAR BOOKING DURATION
            // =========================

            var avgCarDuration = carPeriodApprovedBookings.Any()
                ? carPeriodApprovedBookings.Average(b => (b.car_booking_to - b.car_booking_from).TotalHours)
                : 0;

            ViewBag.AvgCarBookingDuration = Math.Round(avgCarDuration, 1);

            // =========================
            // CAR BOOKING CANCELLATION RATE - DB Level
            // =========================

            var cancelledCarBookingsCount = await carBookingsQuery.CountAsync(b => b.car_booking_request_status == booking_request_status_type.canceled);
            var totalCarBookingsCount = await carBookingsQuery.CountAsync();
            var carCancellationRate = totalCarBookingsCount > 0
                ? Math.Round((double)cancelledCarBookingsCount / totalCarBookingsCount * 100, 1)
                : 0;

            ViewBag.CarCancellationRate = carCancellationRate;

            // =========================
            // CAR BOOKING STATUS DISTRIBUTION - DB Level
            // =========================

            var approvedCarBookingsCount = await carBookingsQuery.CountAsync(b => b.car_booking_request_status == booking_request_status_type.approved);
            var pendingCarBookingsCount = await carBookingsQuery.CountAsync(b => b.car_booking_request_status == booking_request_status_type.pending);
            var rejectedCarBookingsCount = await carBookingsQuery.CountAsync(b => b.car_booking_request_status == booking_request_status_type.rejected);

            ViewBag.CarApprovedPercentage = totalCarBookingsCount > 0 ? Math.Round((double)approvedCarBookingsCount / totalCarBookingsCount * 100, 1) : 0;
            ViewBag.CarPendingPercentage = totalCarBookingsCount > 0 ? Math.Round((double)pendingCarBookingsCount / totalCarBookingsCount * 100, 1) : 0;
            ViewBag.CarRejectedPercentage = totalCarBookingsCount > 0 ? Math.Round((double)rejectedCarBookingsCount / totalCarBookingsCount * 100, 1) : 0;
            ViewBag.CarCancelledPercentage = totalCarBookingsCount > 0 ? Math.Round((double)cancelledCarBookingsCount / totalCarBookingsCount * 100, 1) : 0;

            // =========================
            // DEPARTMENT CAR USAGE - DB Level
            // =========================

            var carDeptUsage = await carBookingsQuery
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved && b.car_booking_from >= periodStart)
                .GroupBy(b => b.emp_id)
                .Select(g => new { EmpId = g.Key, BookingCount = g.Count() })
                .OrderByDescending(d => d.BookingCount)
                .Take(10)
                .ToListAsync();

            var carEmpIds = carDeptUsage.Select(d => d.EmpId.ToString()).ToList();
            var carEmpDepts = await _context.PNT_Person
                .Where(e => carEmpIds.Contains(e.PersonCode))
                .Join(_context.PNM_Dept, e => e.deptID, d => d.deptID, (e, d) => new { e.PersonCode, d.deptName })
                .ToListAsync();

            var carDeptUsageGrouped = carDeptUsage
                .Join(carEmpDepts, d => d.EmpId.ToString(), e => e.PersonCode, (d, e) => new { e.deptName, d.BookingCount })
                .GroupBy(x => x.deptName)
                .Select(g => new { DepartmentName = g.Key, BookingCount = g.Sum(x => x.BookingCount), TotalHours = 0.0 })
                .OrderByDescending(d => d.BookingCount)
                .Take(5)
                .ToList();

            ViewBag.DepartmentCarUsage = carDeptUsageGrouped;

            // =========================
            // CAR CATEGORY DISTRIBUTION - DB Level
            // =========================

            var carCategoryDistribution = await carBookingsQuery
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved && b.car_booking_from >= periodStart)
                .Join(_s1context.MasCar, b => b.car_id, c => c.car_id, (b, c) => c.car_category)
                .GroupBy(cat => cat)
                .Select(g => new { Category = g.Key.ToString(), Count = g.Count() })
                .ToListAsync();

            var catTotal = carCategoryDistribution.Sum(c => c.Count);
            ViewBag.CarCategoryDistribution = carCategoryDistribution.Select(c => new
            {
                c.Category,
                c.Count,
                Percentage = catTotal > 0 ? Math.Round((double)c.Count / catTotal * 100, 1) : 0
            }).OrderByDescending(c => c.Count).ToList();

            // =========================
            // MILEAGE STATISTICS - DB Level
            // =========================

            var mileageStats = await carBookingsQuery
                .Where(b => b.car_returned_date != null && b.car_mileage_after > 0 && b.car_mileage_before > 0)
                .Select(b => new { Mileage = b.car_mileage_after - b.car_mileage_before })
                .ToListAsync();

            ViewBag.TotalMileageDriven = mileageStats.Sum(m => m.Mileage);
            ViewBag.AvgMileagePerTrip = mileageStats.Any() ? Math.Round(mileageStats.Average(m => m.Mileage), 1) : 0;
            ViewBag.TotalReturnedBookings = mileageStats.Count;

            // =========================
            // CARS NEEDING MAINTENANCE - DB Level
            // =========================

            var maintenanceDueDate = DateOnly.FromDateTime(today.AddDays(30));
            var carsNeedingMaintenance = await _s1context.MasCar
            .Where(c => c.car_isactive && c.car_next_maintenance.HasValue && c.car_next_maintenance.Value <= maintenanceDueDate)
            .OrderBy(c => c.car_next_maintenance)
            .ToListAsync(); // Fetch all data first

                    // Then calculate everything in C#
                    var result = carsNeedingMaintenance.Select(c => new
                    {
                        CarMake = c.car_make,
                        CarModel = c.car_model,
                        CarPlate = c.car_license_plate,
                        NextMaintenanceDate = c.car_next_maintenance,
                        DaysUntilMaintenance = c.car_next_maintenance.HasValue
                            ? (c.car_next_maintenance.Value.ToDateTime(TimeOnly.MinValue) - today).Days
                            : 0
                    }).ToList();

            ViewBag.CarsNeedingMaintenance = result;

            // =========================
            // PEAK CAR BOOKING HOURS - DB Level
            // =========================

            var peakCarHoursData = await carBookingsQuery
                .Where(b => b.car_booking_from >= periodStart && b.car_booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.car_booking_from.Hour)
                .Select(g => new { Hour = g.Key, Count = g.Count() })
                .OrderBy(h => h.Hour)
                .ToListAsync();

            ViewBag.PeakCarHours = peakCarHoursData;

            // =========================
            // ACTIVE CAR TRIPS NOW - DB Level
            // =========================

            var activeCarTrips = await carBookingsQuery
                .Where(b => b.car_booking_from <= now && b.car_booking_to >= now &&
                            b.car_booking_request_status == booking_request_status_type.approved)
                .Join(_s1context.MasCar,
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
                .ToListAsync();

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

            // Calculate statistics - only count approved bookings
            var todayRoomBookings = roomBookings.Count(b =>
                b.booking_from.Date == today &&
                b.booking_request_status == booking_request_status_type.approved);
            var todayCarBookings = carBookings.Count(b =>
                b.car_booking_from.Date == today &&
                b.car_booking_request_status == booking_request_status_type.approved);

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
            if (HttpContext.Request.Cookies.TryGetValue("employee_id", out var cookieEncrypted))
            {
                try
                {
                    var cookieEmployeeId = CookieProtector.Unprotect(cookieEncrypted);

                    // Verify the employee still exists in database
                    var employee = _context.PNT_Person.FirstOrDefault(e => e.PersonCode == cookieEmployeeId && e.ResignStatus == true);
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
                catch
                {
                    // Cookie was tampered with or from old unencrypted format — delete it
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

            if (user == null || user.ResignStatus == false)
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
                Response.Cookies.Append("employee_id", CookieProtector.Protect(user.PersonCode), cookieOptions);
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
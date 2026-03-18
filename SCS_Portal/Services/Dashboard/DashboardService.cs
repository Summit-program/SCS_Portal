using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Models;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.Dashboard;

namespace SCS_Portal.Services.Dashboard
{
    public class DashboardService : IDashboardService
    {
        private readonly ApplicationDBContext _context;
        private readonly S1DigitalizeDBContext _s1context;

        public DashboardService(ApplicationDBContext context, S1DigitalizeDBContext s1context)
        {
            _context = context;
            _s1context = s1context;
        }

        public async Task<DashboardViewModel> GetDashboardAsync(int period, DateTime? from = null, DateTime? to = null)
        {
            var vm = new DashboardViewModel();

            var today = DateTime.Today;
            var yesterday = today.AddDays(-1);
            var now = DateTime.Now;

            DateTime periodStart;
            DateTime periodEnd;

            if (from.HasValue && to.HasValue && from.Value <= to.Value)
            {
                periodStart = from.Value.Date;
                periodEnd = to.Value.Date;
                period = (int)(periodEnd - periodStart).TotalDays + 1;
                vm.FilterDateFrom = periodStart.ToString("yyyy-MM-dd");
                vm.FilterDateTo = periodEnd.ToString("yyyy-MM-dd");
            }
            else
            {
                period = period switch { 7 => 7, 90 => 90, _ => 30 };
                periodStart = today.AddDays(-(period - 1));
                periodEnd = today;
            }

            vm.SelectedPeriod = period;

            var todayStart = today;
            var todayEnd = today.AddDays(1);
            var yesterdayStart = yesterday;
            var yesterdayEnd = today;
            var periodEndExclusive = periodEnd.AddDays(1);

            var roomBookingsQuery = _s1context.TrnBooking.AsNoTracking();
            var carBookingsQuery = _s1context.TrnCarBooking.AsNoTracking();

            // Master data counts
            var totalRooms = await _s1context.MasMeetingRoom.CountAsync(r => r.meeting_room_isactive);
            var totalCars = await _s1context.MasCar.CountAsync(c => c.car_isactive);

            // =========================================================
            // BATCHED ROOM COUNTS — single query for all room stat counts
            // =========================================================
            var roomStats = await roomBookingsQuery
                .GroupBy(b => 1)
                .Select(g => new
                {
                    TodayApproved = g.Count(b =>
                        b.booking_from >= todayStart && b.booking_from < todayEnd &&
                        b.booking_request_status == booking_request_status_type.approved),
                    YesterdayApproved = g.Count(b =>
                        b.booking_from >= yesterdayStart && b.booking_from < yesterdayEnd &&
                        b.booking_request_status == booking_request_status_type.approved),
                    ActiveNow = g.Count(b =>
                        b.booking_from <= now && b.booking_to >= now &&
                        b.booking_request_status == booking_request_status_type.approved),
                    Pending = g.Count(b =>
                        b.booking_request_status == booking_request_status_type.pending),
                    Approved = g.Count(b =>
                        b.booking_request_status == booking_request_status_type.approved),
                    Rejected = g.Count(b =>
                        b.booking_request_status == booking_request_status_type.rejected),
                    Cancelled = g.Count(b =>
                        b.booking_request_status == booking_request_status_type.canceled),
                    Total = g.Count()
                })
                .FirstOrDefaultAsync();

            // =========================================================
            // BATCHED CAR COUNTS — single query for all car stat counts
            // =========================================================
            var carStats = await carBookingsQuery
                .GroupBy(b => 1)
                .Select(g => new
                {
                    TodayApproved = g.Count(b =>
                        b.car_booking_from >= todayStart && b.car_booking_from < todayEnd &&
                        b.car_booking_request_status == booking_request_status_type.approved),
                    YesterdayApproved = g.Count(b =>
                        b.car_booking_from >= yesterdayStart && b.car_booking_from < yesterdayEnd &&
                        b.car_booking_request_status == booking_request_status_type.approved),
                    ActiveNow = g.Count(b =>
                        b.car_booking_from <= now && b.car_booking_to >= now &&
                        b.car_booking_request_status == booking_request_status_type.approved),
                    Pending = g.Count(b =>
                        b.car_booking_request_status == booking_request_status_type.pending),
                    Approved = g.Count(b =>
                        b.car_booking_request_status == booking_request_status_type.approved),
                    Rejected = g.Count(b =>
                        b.car_booking_request_status == booking_request_status_type.rejected),
                    Cancelled = g.Count(b =>
                        b.car_booking_request_status == booking_request_status_type.canceled),
                    Total = g.Count()
                })
                .FirstOrDefaultAsync();

            // =========================================================
            // TOP 4 STAT CARDS
            // =========================================================
            var todayRoomBookings = roomStats?.TodayApproved ?? 0;
            var yesterdayRoomBookings = roomStats?.YesterdayApproved ?? 0;
            var roomBookingTrend = CalculateTrend(todayRoomBookings, yesterdayRoomBookings);

            vm.TodayRoomBookings = todayRoomBookings;
            vm.RoomBookingTrend = roomBookingTrend;
            vm.RoomBookingTrendDirection = roomBookingTrend >= 0 ? "up" : "down";

            var todayCarBookings = carStats?.TodayApproved ?? 0;
            var yesterdayCarBookings = carStats?.YesterdayApproved ?? 0;
            var carBookingTrend = CalculateTrend(todayCarBookings, yesterdayCarBookings);

            vm.TodayCarBookings = todayCarBookings;
            vm.CarBookingTrend = carBookingTrend;
            vm.CarBookingTrendDirection = carBookingTrend >= 0 ? "up" : "down";

            vm.ActiveBookings = (roomStats?.ActiveNow ?? 0) + (carStats?.ActiveNow ?? 0);
            vm.PendingApprovals = (roomStats?.Pending ?? 0) + (carStats?.Pending ?? 0);

            // =========================================================
            // ROOM AVAILABILITY
            // =========================================================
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

            vm.OccupiedRooms = currentlyOccupiedRooms;
            vm.ReservedRooms = upcomingRoomBookings;
            vm.AvailableRooms = totalRooms - currentlyOccupiedRooms;
            vm.TotalRooms = totalRooms;

            // =========================================================
            // CAR AVAILABILITY
            // =========================================================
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

            vm.UsedCars = currentlyUsedCars;
            vm.ReservedCars = upcomingCarBookings;
            vm.AvailableCars = totalCars - currentlyUsedCars;
            vm.TotalCars = totalCars;

            // =========================================================
            // BOOKING TRENDS (period)
            // =========================================================
            var periodTrendsRoom = await roomBookingsQuery
                .Where(b => b.booking_from >= periodStart && b.booking_from < periodEndExclusive &&
                           b.booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.booking_from.Date)
                .Select(g => new { Date = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Date, x => x.Count);

            var periodTrendsCar = await carBookingsQuery
                .Where(b => b.car_booking_from >= periodStart && b.car_booking_from < periodEndExclusive &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.car_booking_from.Date)
                .Select(g => new { Date = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Date, x => x.Count);

            var bookingTrends = new List<BookingTrendItem>();
            for (int i = period - 1; i >= 0; i--)
            {
                var date = today.AddDays(-i);
                periodTrendsRoom.TryGetValue(date, out var roomCount);
                periodTrendsCar.TryGetValue(date, out var carCount);
                bookingTrends.Add(new BookingTrendItem
                {
                    date = period <= 7 ? date.ToString("MMM dd") : date.ToString("MM/dd"),
                    roomBookings = roomCount,
                    carBookings = carCount,
                    totalBookings = roomCount + carCount
                });
            }
            vm.BookingTrends = bookingTrends;

            // =========================================================
            // ROOM BOOKING STATUS DISTRIBUTION
            // =========================================================
            var totalRoomBookings = roomStats?.Total ?? 0;
            vm.ApprovedPercentage = totalRoomBookings > 0 ? Math.Round((double)(roomStats!.Approved) / totalRoomBookings * 100, 1) : 0;
            vm.PendingPercentage = totalRoomBookings > 0 ? Math.Round((double)(roomStats!.Pending) / totalRoomBookings * 100, 1) : 0;
            vm.RejectedPercentage = totalRoomBookings > 0 ? Math.Round((double)(roomStats!.Rejected) / totalRoomBookings * 100, 1) : 0;
            vm.CancelledPercentage = totalRoomBookings > 0 ? Math.Round((double)(roomStats!.Cancelled) / totalRoomBookings * 100, 1) : 0;

            // =========================================================
            // CAR BOOKING STATUS DISTRIBUTION
            // =========================================================
            var totalCarBookingsCount = carStats?.Total ?? 0;
            vm.CarApprovedPercentage = totalCarBookingsCount > 0 ? Math.Round((double)(carStats!.Approved) / totalCarBookingsCount * 100, 1) : 0;
            vm.CarPendingPercentage = totalCarBookingsCount > 0 ? Math.Round((double)(carStats!.Pending) / totalCarBookingsCount * 100, 1) : 0;
            vm.CarRejectedPercentage = totalCarBookingsCount > 0 ? Math.Round((double)(carStats!.Rejected) / totalCarBookingsCount * 100, 1) : 0;
            vm.CarCancelledPercentage = totalCarBookingsCount > 0 ? Math.Round((double)(carStats!.Cancelled) / totalCarBookingsCount * 100, 1) : 0;

            // Cancellation rates
            vm.CancellationRate = vm.CancelledPercentage;
            vm.CarCancellationRate = totalCarBookingsCount > 0
                ? Math.Round((double)(carStats!.Cancelled) / totalCarBookingsCount * 100, 1)
                : 0;

            // =========================================================
            // OCCUPANCY RATE & AVG MEETING DURATION (room period data)
            // =========================================================
            var periodApprovedBookings = await roomBookingsQuery
                .Where(b => b.booking_from >= periodStart && b.booking_from < periodEndExclusive && b.booking_request_status == booking_request_status_type.approved)
                .Select(b => new { b.booking_from, b.booking_to })
                .ToListAsync();

            var totalBookingHoursPeriod = periodApprovedBookings.Sum(b => (b.booking_to - b.booking_from).TotalHours);
            var workingHoursPerDay = 10;
            var totalAvailableHoursPeriod = totalRooms * period * workingHoursPerDay;
            var occupancyRate = totalAvailableHoursPeriod > 0
                ? Math.Round(totalBookingHoursPeriod / totalAvailableHoursPeriod * 100, 1)
                : 0;
            vm.OccupancyRatePeriod = Math.Min(occupancyRate, 100);

            var avgDuration = periodApprovedBookings.Any()
                ? periodApprovedBookings.Average(b => (b.booking_to - b.booking_from).TotalHours)
                : 0;
            vm.AvgMeetingDuration = Math.Round(avgDuration, 1);

            // =========================================================
            // CAR UTILIZATION RATE & AVG CAR DURATION
            // =========================================================
            var carPeriodApprovedBookings = await carBookingsQuery
                .Where(b => b.car_booking_from >= periodStart && b.car_booking_from < periodEndExclusive && b.car_booking_request_status == booking_request_status_type.approved)
                .Select(b => new { b.car_booking_from, b.car_booking_to })
                .ToListAsync();

            var validCarBookings = carPeriodApprovedBookings.Where(b => b.car_booking_to > b.car_booking_from).ToList();
            var totalCarBookingHoursPeriod = validCarBookings.Sum(b => (b.car_booking_to - b.car_booking_from).TotalHours);
            var totalCarAvailableHoursPeriod = totalCars * period * workingHoursPerDay;
            var carUtilizationRatePeriod = totalCarAvailableHoursPeriod > 0
                ? Math.Round(totalCarBookingHoursPeriod / totalCarAvailableHoursPeriod * 100, 1)
                : 0;
            vm.CarUtilizationRatePeriod = Math.Min(carUtilizationRatePeriod, 100);

            var avgCarDuration = validCarBookings.Any()
                ? validCarBookings.Average(b => (b.car_booking_to - b.car_booking_from).TotalHours)
                : 0;
            vm.AvgCarBookingDuration = Math.Round(avgCarDuration, 1);

            // =========================================================
            // LEAD TIME — Room
            // =========================================================
            var roomLeadTimeData = await roomBookingsQuery
                .Where(b => b.booking_request_status == booking_request_status_type.approved && b.booking_from >= periodStart && b.booking_from < periodEndExclusive)
                .Select(b => new { b.booking_from, b.created_date })
                .ToListAsync();

            var roomLeadTimes = roomLeadTimeData
                .Where(b => b.created_date != default)
                .Select(b => (b.booking_from - b.created_date).TotalHours)
                .Where(h => h > 0)
                .ToList();

            var avgRoomLeadTime = roomLeadTimes.Any() ? Math.Round(roomLeadTimes.Average(), 1) : 0;
            vm.AvgRoomLeadTimeDays = Math.Round(avgRoomLeadTime / 24, 1);

            // Last-minute room bookings (< 2 hours advance)
            var lastMinuteRoomBookings = roomLeadTimeData
                .Count(b => b.created_date != default &&
                           (b.booking_from - b.created_date).TotalHours < 2 &&
                           (b.booking_from - b.created_date).TotalHours >= 0);

            var totalPeriodRoomBookings = roomLeadTimeData.Count;
            vm.TotalPeriodRoomBookings = totalPeriodRoomBookings;
            vm.LastMinuteRoomRate = totalPeriodRoomBookings > 0
                ? Math.Round((double)lastMinuteRoomBookings / totalPeriodRoomBookings * 100, 1)
                : 0;

            // Room turnover rate
            vm.RoomTurnoverRate = totalRooms > 0 && period > 0
                ? Math.Round((double)totalPeriodRoomBookings / (totalRooms * period), 2)
                : 0;

            // =========================================================
            // LEAD TIME — Car
            // =========================================================
            var carLeadTimeData = await carBookingsQuery
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved && b.car_booking_from >= periodStart && b.car_booking_from < periodEndExclusive)
                .Select(b => new { b.car_booking_from, b.created_date })
                .ToListAsync();

            var carLeadTimes = carLeadTimeData
                .Where(b => b.created_date != default)
                .Select(b => (b.car_booking_from - b.created_date).TotalHours)
                .Where(h => h > 0)
                .ToList();

            var avgCarLeadTime = carLeadTimes.Any() ? Math.Round(carLeadTimes.Average(), 1) : 0;
            vm.AvgCarLeadTimeDays = Math.Round(avgCarLeadTime / 24, 1);

            // Last-minute car bookings
            var lastMinuteCarBookings = carLeadTimeData
                .Count(b => b.created_date != default &&
                           (b.car_booking_from - b.created_date).TotalHours < 2 &&
                           (b.car_booking_from - b.created_date).TotalHours >= 0);

            var totalPeriodCarBookings = carLeadTimeData.Count;
            vm.TotalPeriodCarBookings = totalPeriodCarBookings;
            vm.LastMinuteCarRate = totalPeriodCarBookings > 0
                ? Math.Round((double)lastMinuteCarBookings / totalPeriodCarBookings * 100, 1)
                : 0;

            // Car turnover rate
            vm.CarTurnoverRate = totalCars > 0 && period > 0
                ? Math.Round((double)totalPeriodCarBookings / (totalCars * period), 2)
                : 0;

            // =========================================================
            // PEAK HOURS HEATMAP
            // =========================================================
            var heatmapRawData = await roomBookingsQuery
                .Where(b => b.booking_from >= periodStart && b.booking_from < periodEndExclusive && b.booking_request_status == booking_request_status_type.approved)
                .Select(b => new { DayOfWeek = (int)b.booking_from.DayOfWeek, Hour = b.booking_from.Hour })
                .ToListAsync();

            var heatmapData = new int[7, 24];
            foreach (var item in heatmapRawData)
            {
                heatmapData[item.DayOfWeek, item.Hour]++;
            }

            var heatmapList = new List<HeatmapItem>();
            var dayNames = new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
            for (int day = 0; day < 7; day++)
            {
                for (int hour = 0; hour < 24; hour++)
                {
                    if (heatmapData[day, hour] > 0)
                    {
                        heatmapList.Add(new HeatmapItem { day = dayNames[day], hour = hour, count = heatmapData[day, hour] });
                    }
                }
            }
            vm.PeakHoursHeatmap = heatmapList;

            // =========================================================
            // POPULAR ROOMS (Top 5)
            // =========================================================
            vm.PopularRooms = await roomBookingsQuery
                .Where(b => b.booking_from >= periodStart && b.booking_from < periodEndExclusive &&
                           b.booking_request_status == booking_request_status_type.approved)
                .GroupBy(b => b.meeting_room_id)
                .Select(g => new { RoomId = g.Key, BookingCount = g.Count() })
                .OrderByDescending(r => r.BookingCount)
                .Take(5)
                .Join(_s1context.MasMeetingRoom,
                    pr => pr.RoomId,
                    r => r.meeting_room_id,
                    (pr, r) => new PopularRoomItem
                    {
                        RoomName = r.meeting_room_name,
                        RoomShortName = r.meeting_room_shortname!,
                        Location = r.meeting_room_location.ToString(),
                        BookingCount = pr.BookingCount,
                        Capacity = r.meeting_room_capacity
                    })
                .ToListAsync();

            // =========================================================
            // POPULAR CARS (Top 5)
            // =========================================================
            vm.PopularCars = await carBookingsQuery
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved && b.car_booking_from >= periodStart && b.car_booking_from < periodEndExclusive)
                .GroupBy(b => b.car_id)
                .Select(g => new { CarId = g.Key, BookingCount = g.Count() })
                .OrderByDescending(c => c.BookingCount)
                .Take(5)
                .Join(_s1context.MasCar,
                    pc => pc.CarId,
                    c => c.car_id,
                    (pc, c) => new PopularCarItem
                    {
                        CarMake = c.car_make,
                        CarModel = c.car_model,
                        CarPlate = c.car_license_plate,
                        Category = c.car_category.ToString(),
                        BookingCount = pc.BookingCount,
                        Seats = c.car_seat
                    })
                .ToListAsync();

            // =========================================================
            // RECENT ROOM BOOKINGS (Last 10)
            // =========================================================
            vm.RecentBookings = await roomBookingsQuery
                .OrderByDescending(b => b.created_date)
                .Take(10)
                .Join(_s1context.MasMeetingRoom,
                    b => b.meeting_room_id,
                    r => r.meeting_room_id,
                    (b, r) => new RecentRoomBookingItem
                    {
                        booking_id = b.booking_id,
                        booking_title = b.booking_title,
                        booking_from = b.booking_from,
                        booking_to = b.booking_to,
                        booking_request_status = b.booking_request_status.ToString(),
                        emp_id = b.emp_id.ToString(),
                        RoomName = r.meeting_room_name,
                        RoomShortName = r.meeting_room_shortname!,
                        Location = r.meeting_room_location.ToString(),
                        booking_participant_number = b.booking_participant_number,
                        created_date = b.created_date
                    })
                .ToListAsync();

            // =========================================================
            // RECENT CAR BOOKINGS (Last 10)
            // =========================================================
            vm.RecentCarBookings = await carBookingsQuery
                .OrderByDescending(b => b.created_date)
                .Take(10)
                .Join(_s1context.MasCar,
                    b => b.car_id,
                    c => c.car_id,
                    (b, c) => new RecentCarBookingItem
                    {
                        car_booking_id = b.car_booking_id,
                        car_booking_title = b.car_booking_title,
                        car_booking_from = b.car_booking_from,
                        car_booking_to = b.car_booking_to,
                        car_booking_request_status = b.car_booking_request_status.ToString(),
                        emp_id = b.emp_id.ToString(),
                        CarMake = c.car_make,
                        CarModel = c.car_model,
                        CarPlate = c.car_license_plate,
                        Category = c.car_category.ToString(),
                        car_booking_reason = b.car_booking_reason,
                        created_date = b.created_date
                    })
                .ToListAsync();

            // =========================================================
            // UPCOMING ROOM BOOKINGS TODAY
            // =========================================================
            vm.UpcomingToday = await roomBookingsQuery
                .Where(b => b.booking_from >= now &&
                           b.booking_request_status == booking_request_status_type.approved)
                .OrderBy(b => b.booking_from)
                .Take(5)
                .Join(_s1context.MasMeetingRoom,
                    b => b.meeting_room_id,
                    r => r.meeting_room_id,
                    (b, r) => new UpcomingRoomItem
                    {
                        booking_title = b.booking_title,
                        booking_from = b.booking_from,
                        booking_to = b.booking_to,
                        RoomName = r.meeting_room_name,
                        RoomShortName = r.meeting_room_shortname!,
                        booking_participant_number = b.booking_participant_number
                    })
                .ToListAsync();

            // =========================================================
            // UPCOMING CAR BOOKINGS TODAY
            // =========================================================
            vm.UpcomingCarsToday = await carBookingsQuery
                .Where(b => b.car_booking_from >= now &&
                           b.car_booking_request_status == booking_request_status_type.approved)
                .OrderBy(b => b.car_booking_from)
                .Take(5)
                .Join(_s1context.MasCar,
                    b => b.car_id,
                    c => c.car_id,
                    (b, c) => new UpcomingCarItem
                    {
                        car_booking_title = b.car_booking_title,
                        car_booking_from = b.car_booking_from,
                        car_booking_to = b.car_booking_to,
                        CarMake = c.car_make,
                        CarModel = c.car_model,
                        CarPlate = c.car_license_plate,
                        car_booking_reason = b.car_booking_reason
                    })
                .ToListAsync();

            // =========================================================
            // ACTIVE CAR TRIPS NOW
            // =========================================================
            vm.ActiveCarTrips = await carBookingsQuery
                .Where(b => b.car_booking_from <= now && b.car_booking_to >= now &&
                            b.car_booking_request_status == booking_request_status_type.approved)
                .Join(_s1context.MasCar,
                    b => b.car_id,
                    c => c.car_id,
                    (b, c) => new ActiveCarTripItem
                    {
                        car_booking_title = b.car_booking_title,
                        car_booking_from = b.car_booking_from,
                        car_booking_to = b.car_booking_to,
                        CarMake = c.car_make,
                        CarModel = c.car_model,
                        CarPlate = c.car_license_plate,
                        emp_id = b.emp_id.ToString()
                    })
                .ToListAsync();

            // =========================================================
            // DEPARTMENT ROOM USAGE
            // =========================================================
            var departmentUsage = await roomBookingsQuery
                .Where(b => b.booking_request_status == booking_request_status_type.approved && b.booking_from >= periodStart && b.booking_from < periodEndExclusive)
                .GroupBy(b => b.emp_id)
                .Select(g => new { EmpId = g.Key, BookingCount = g.Count() })
                .OrderByDescending(d => d.BookingCount)
                .Take(10)
                .ToListAsync();

            var empIds = departmentUsage.Select(d => d.EmpId.ToString()).ToList();
            var empDepts = await _context.PNT_Person
                .Where(e => e.PersonCode != null && empIds.Contains(e.PersonCode))
                .Join(_context.PNM_Dept, e => e.deptID, d => d.deptID, (e, d) => new { e.PersonCode, d.deptName })
                .ToListAsync();

            vm.DepartmentUsage = departmentUsage
                .Join(empDepts, d => d.EmpId.ToString(), e => e.PersonCode, (d, e) => new { e.deptName, d.BookingCount })
                .GroupBy(x => x.deptName)
                .Select(g => new DepartmentUsageItem { DepartmentName = g.Key ?? "N/A", BookingCount = g.Sum(x => x.BookingCount) })
                .OrderByDescending(d => d.BookingCount)
                .Take(5)
                .ToList();

            // =========================================================
            // DEPARTMENT CAR USAGE
            // =========================================================
            var carDeptUsage = await carBookingsQuery
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved && b.car_booking_from >= periodStart && b.car_booking_from < periodEndExclusive)
                .GroupBy(b => b.emp_id)
                .Select(g => new { EmpId = g.Key, BookingCount = g.Count() })
                .OrderByDescending(d => d.BookingCount)
                .Take(10)
                .ToListAsync();

            var carEmpIds = carDeptUsage.Select(d => d.EmpId.ToString()).ToList();
            var carEmpDepts = await _context.PNT_Person
                .Where(e => e.PersonCode != null && carEmpIds.Contains(e.PersonCode))
                .Join(_context.PNM_Dept, e => e.deptID, d => d.deptID, (e, d) => new { e.PersonCode, d.deptName })
                .ToListAsync();

            vm.DepartmentCarUsage = carDeptUsage
                .Join(carEmpDepts, d => d.EmpId.ToString(), e => e.PersonCode, (d, e) => new { e.deptName, d.BookingCount })
                .GroupBy(x => x.deptName)
                .Select(g => new DepartmentUsageItem { DepartmentName = g.Key ?? "N/A", BookingCount = g.Sum(x => x.BookingCount) })
                .OrderByDescending(d => d.BookingCount)
                .Take(5)
                .ToList();

            // =========================================================
            // CARS NEEDING MAINTENANCE
            // =========================================================
            var maintenanceDueDate = DateOnly.FromDateTime(today.AddDays(30));
            var carsNeedingMaintenance = await _s1context.MasCar
                .Where(c => c.car_isactive && c.car_next_maintenance.HasValue && c.car_next_maintenance.Value <= maintenanceDueDate)
                .OrderBy(c => c.car_next_maintenance)
                .ToListAsync();

            vm.CarsNeedingMaintenance = carsNeedingMaintenance.Select(c => new MaintenanceCarItem
            {
                CarMake = c.car_make,
                CarModel = c.car_model,
                CarPlate = c.car_license_plate,
                NextMaintenanceDate = c.car_next_maintenance,
                DaysUntilMaintenance = c.car_next_maintenance.HasValue
                    ? (c.car_next_maintenance.Value.ToDateTime(TimeOnly.MinValue) - today).Days
                    : 0
            }).ToList();

            // =========================================================
            // DATE / TIME
            // =========================================================
            vm.CurrentDate = today.ToString("dddd, dd MMMM , yyyy", System.Globalization.CultureInfo.InvariantCulture);
            vm.CurrentTime = DateTime.Now.ToString("HH:mm");

            return vm;
        }

        private static double CalculateTrend(int current, int previous)
        {
            if (previous == 0) return current > 0 ? 100 : 0;
            return Math.Round(((double)(current - previous) / previous) * 100, 2);
        }
    }
}
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.CarReport;
using System.Globalization;

namespace SCS_Portal.Services.CarReport
{
    public class CarReportService : ICarReportService
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly S1DigitalizeDBContext _s1context;

        public CarReportService(ApplicationDBContext tigercontext, S1DigitalizeDBContext s1context)
        {
            _tigercontext = tigercontext;
            _s1context = s1context;
        }

        public CarReportResult GetReportData(DateTime from, DateTime to, int? carId, string? groupCode)
        {
            var allBookings = _s1context.TrnCarBooking.ToList();
            var allCars = _s1context.MasCar.ToList();

            var fromDate = from.Date;
            var toDate = to.Date.AddDays(1);

            var filteredBookings = allBookings
                .Where(b => b.car_booking_from < toDate && b.car_booking_to >= fromDate)
                .ToList();

            if (carId.HasValue)
                filteredBookings = filteredBookings.Where(b => b.car_id == carId.Value).ToList();

            if (!string.IsNullOrEmpty(groupCode))
            {
                var deptId = _tigercontext.PNM_Dept
                    .Where(d => d.deptCode == groupCode)
                    .Select(d => d.deptID)
                    .FirstOrDefault();

                var deptEmpIds = _tigercontext.PNT_Person
                    .Where(p => p.deptID == deptId && p.ResignStatus == true && p.ChkDeletePerson == true)
                    .Select(p => p.PersonCode)
                    .ToList();

                filteredBookings = filteredBookings
                    .Where(b => deptEmpIds.Contains(b.emp_id.ToString()))
                    .ToList();
            }

            var allEmpIds = filteredBookings.Select(b => b.emp_id.ToString()).Distinct().ToList();
            var empPersons = _tigercontext.PNT_Person
                .Where(p => p.PersonCode != null && allEmpIds.Contains(p.PersonCode))
                .ToList()
                // Tiger HR can hold duplicate/ghost rows per PersonCode; keep one (prefer active)
                // so the ToDictionary calls below can't throw on a duplicate key.
                .GroupBy(p => p.PersonCode!)
                .Select(g => g.OrderByDescending(x => x.ChkDeletePerson)
                              .ThenByDescending(x => x.ResignStatus)
                              .First())
                .ToList();

            var empDeptMap = empPersons.ToDictionary(p => p.PersonCode ?? "", p => p.deptID);
            var allDepts = _tigercontext.PNM_Dept.ToList();
            var deptNameMap = allDepts.ToDictionary(d => d.deptID, d => d.deptName ?? "Unknown");
            var empNameMap = empPersons.ToDictionary(p => p.PersonCode ?? "", p => $"{p.FnameE} {p.LnameE}");
            var carMap = allCars.ToDictionary(c => c.car_id, c => c.car_license_plate);

            return new CarReportResult
            {
                UsageStats = BuildUsageStats(filteredBookings),
                DepartmentStats = BuildDepartmentStats(filteredBookings, empDeptMap, deptNameMap),
                MileageStats = BuildMileageStats(allCars, allBookings, carId, fromDate, toDate),
                MaintenanceStats = BuildMaintenanceStats(allCars, allBookings, carId),
                RecentBookings = BuildRecentBookings(filteredBookings, carMap, empNameMap),
                CarStatuses = BuildCarStatuses(allCars, allBookings)
            };
        }

        private static string CalcMaintenanceStatus(DateOnly? nextDate, int? kmUntilService)
        {
            if (!nextDate.HasValue && !kmUntilService.HasValue) return "unknown";

            var today = DateOnly.FromDateTime(DateTime.Today);
            bool dateOverdue = nextDate.HasValue && nextDate.Value < today;
            bool mileageOverdue = kmUntilService.HasValue && kmUntilService.Value <= 0;
            if (dateOverdue || mileageOverdue) return "overdue";

            bool dateDueSoon = nextDate.HasValue && nextDate.Value <= today.AddDays(30);
            bool mileageDueSoon = kmUntilService.HasValue && kmUntilService.Value <= 500;
            if (dateDueSoon || mileageDueSoon) return "due-soon";

            return "ok";
        }

        private static int GetCurrentMileage(Models.CarBooking.MasCarModel car, List<Models.CarBooking.TrnCarBookingModel> allBookings)
        {
            var mileage = allBookings
                .Where(b => b.car_id == car.car_id && b.car_mileage_after > 0 && b.car_mileage_after > b.car_mileage_before)
                .OrderByDescending(b => b.car_booking_to)
                .Select(b => b.car_mileage_after)
                .FirstOrDefault();
            return mileage == 0 ? car.car_first_mileage : mileage;
        }

        private UsageStatsDto BuildUsageStats(List<Models.CarBooking.TrnCarBookingModel> bookings)
        {
            var dailyTrend = bookings
                .GroupBy(b => b.car_booking_from.Date)
                .OrderBy(g => g.Key)
                .Select(g => new DailyTrendDto
                {
                    Date = g.Key.ToString("dd MMM", CultureInfo.InvariantCulture),
                    Count = g.Count()
                })
                .ToList();

            return new UsageStatsDto
            {
                Total = bookings.Count,
                Approved = bookings.Count(b => b.car_booking_request_status == booking_request_status_type.approved),
                Rejected = bookings.Count(b => b.car_booking_request_status == booking_request_status_type.rejected),
                Canceled = bookings.Count(b => b.car_booking_request_status == booking_request_status_type.canceled),
                Pending = bookings.Count(b => b.car_booking_request_status == booking_request_status_type.pending),
                DailyTrend = dailyTrend
            };
        }

        private List<DepartmentStatDto> BuildDepartmentStats(
            List<Models.CarBooking.TrnCarBookingModel> bookings,
            Dictionary<string, decimal> empDeptMap,
            Dictionary<decimal, string> deptNameMap)
        {
            return bookings
                .Where(b => b.car_booking_request_status == booking_request_status_type.approved)
                .GroupBy(b =>
                {
                    var empCode = b.emp_id.ToString();
                    if (empDeptMap.TryGetValue(empCode, out var deptId) && deptNameMap.TryGetValue(deptId, out var deptName))
                        return deptName;
                    return "Unknown";
                })
                .Select(g => new DepartmentStatDto { Department = g.Key, Count = g.Count() })
                .OrderByDescending(g => g.Count)
                .ToList();
        }

        private List<MileageStatDto> BuildMileageStats(
            List<Models.CarBooking.MasCarModel> allCars,
            List<Models.CarBooking.TrnCarBookingModel> allBookings,
            int? carId, DateTime from, DateTime to)
        {
            return allCars
                .Where(c => !carId.HasValue || c.car_id == carId.Value)
                .Select(car =>
                {
                    var currentMileage = GetCurrentMileage(car, allBookings);

                    var carBookings = allBookings
                        .Where(b => b.car_id == car.car_id && b.car_mileage_after > 0 && b.car_mileage_after > b.car_mileage_before)
                        .ToList();

                    var totalMileageUsed = carBookings.Sum(b => b.car_mileage_after - b.car_mileage_before);

                    var totalMileageUsage = carBookings
                        .Where(b => b.car_booking_from < to && b.car_booking_to >= from)
                        .GroupBy(b => b.car_booking_from.Date)
                        .Select(g => new DailyUsageDto
                        {
                            Date = g.Key.ToString("dd MMM yyyy", CultureInfo.InvariantCulture),
                            Distance = g.Sum(b => b.car_mileage_after - b.car_mileage_before)
                        })
                        .OrderBy(d => d.Date)
                        .ToList();

                    int? kmUntilService = car.car_next_maintenance_mileage.HasValue
                        ? car.car_next_maintenance_mileage.Value - currentMileage
                        : null;

                    return new MileageStatDto
                    {
                        CarPlate = car.car_license_plate,
                        CarName = $"{car.car_make} {car.car_model}",
                        CurrentMileage = currentMileage,
                        TotalMileageUsedByCar = totalMileageUsed,
                        NextMaintenanceMileage = car.car_next_maintenance_mileage,
                        KmUntilService = kmUntilService,
                        TotalMileageUsage = totalMileageUsage
                    };
                })
                .ToList();
        }

        private List<MaintenanceStatDto> BuildMaintenanceStats(
            List<Models.CarBooking.MasCarModel> allCars,
            List<Models.CarBooking.TrnCarBookingModel> allBookings,
            int? carId)
        {
            return allCars
                .Where(c => !carId.HasValue || c.car_id == carId.Value)
                .Select(car =>
                {
                    var currentMileage = GetCurrentMileage(car, allBookings);
                    int? kmUntilService = car.car_next_maintenance_mileage.HasValue
                        ? car.car_next_maintenance_mileage.Value - currentMileage
                        : null;

                    return new MaintenanceStatDto
                    {
                        CarPlate = car.car_license_plate,
                        CarName = $"{car.car_make} {car.car_model}",
                        LastMaintenance = car.car_latest_maintenance?.ToString("dd MMM yyyy"),
                        NextMaintenanceDate = car.car_next_maintenance?.ToString("dd MMM yyyy"),
                        NextMaintenanceMileage = car.car_next_maintenance_mileage,
                        CurrentMileage = currentMileage,
                        KmUntilService = kmUntilService,
                        MaintenanceStatus = CalcMaintenanceStatus(car.car_next_maintenance, kmUntilService)
                    };
                })
                .ToList();
        }

        private List<RecentBookingDto> BuildRecentBookings(
            List<Models.CarBooking.TrnCarBookingModel> bookings,
            Dictionary<int, string> carMap,
            Dictionary<string, string> empNameMap)
        {
            return bookings
                .OrderByDescending(b => b.car_booking_from)
                .Select(b => new RecentBookingDto
                {
                    Id = b.car_booking_id,
                    Car = carMap.GetValueOrDefault(b.car_id, "Unknown"),
                    Title = b.car_booking_title,
                    Employee = empNameMap.GetValueOrDefault(b.emp_id.ToString(), b.emp_id.ToString()),
                    From = b.car_booking_from.ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture),
                    To = b.car_returned_date?.ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture) ?? "-",
                    Reason = b.car_booking_reason,
                    Status = b.car_booking_request_status.ToString(),
                    Duration = (int)Math.Max(1, Math.Ceiling((b.car_booking_to - b.car_booking_from).TotalDays))
                })
                .ToList();
        }

        private List<CarStatusDto> BuildCarStatuses(
            List<Models.CarBooking.MasCarModel> allCars,
            List<Models.CarBooking.TrnCarBookingModel> allBookings)
        {
            var now = DateTime.Now;
            return allCars.Select(car =>
            {
                string status;
                if (!car.car_isactive)
                {
                    status = "Inactive";
                }
                else
                {
                    var activeBooking = allBookings
                        .Where(b => b.car_id == car.car_id
                            && b.car_booking_request_status == booking_request_status_type.approved)
                        .OrderByDescending(b => b.car_booking_from)
                        .FirstOrDefault(b =>
                            (b.car_booking_from <= now && b.car_booking_to > now && b.car_mileage_after == 0) ||
                            (b.car_booking_to <= now && b.car_mileage_after == 0));

                    if (activeBooking != null)
                    {
                        if (activeBooking.car_booking_from <= now && activeBooking.car_booking_to > now && activeBooking.car_mileage_after == 0)
                            status = "In Use";
                        else if (activeBooking.car_booking_to <= now && activeBooking.car_mileage_after == 0)
                            status = "Not Returned";
                        else
                            status = "Available";
                    }
                    else
                    {
                        status = "Available";
                    }
                }

                var currentMileage = GetCurrentMileage(car, allBookings);
                int? kmUntilService = car.car_next_maintenance_mileage.HasValue
                    ? car.car_next_maintenance_mileage.Value - currentMileage
                    : null;

                return new CarStatusDto
                {
                    Plate = car.car_license_plate,
                    Name = $"{car.car_make} {car.car_model}",
                    Status = status,
                    Image = car.car_image,
                    NextMaintenanceDate = car.car_next_maintenance?.ToString("dd MMM yyyy"),
                    KmUntilService = kmUntilService,
                    MaintenanceStatus = CalcMaintenanceStatus(car.car_next_maintenance, kmUntilService)
                };
            }).ToList();
        }
    }
}

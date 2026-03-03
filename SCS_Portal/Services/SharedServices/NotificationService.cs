using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.SharedServices
{
    public class NotificationService : INotificationService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;
        private readonly IEmployeeLookupService _employeeLookup;

        public NotificationService(
            S1DigitalizeDBContext s1context,
            ApplicationDBContext tigercontext,
            IEmployeeLookupService employeeLookup)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
            _employeeLookup = employeeLookup;
        }

        public NotificationCounts GetNotificationCounts(string? employeeId, HashSet<string> perms)
        {
            var counts = new NotificationCounts();
            var now = DateTime.Now;

            bool has(string code) => perms.Contains(code);

            int.TryParse(employeeId, out int currentEmpId);

            // Get active cars and rooms
            var activeCars   = _s1context.MasCar.Where(c => c.car_isactive == true).ToList();
            var activeCarIds = activeCars.Select(c => c.car_id).ToHashSet();
            var activeRoomIds = _s1context.MasMeetingRoom
                .Where(r => r.meeting_room_isactive == true)
                .Select(r => r.meeting_room_id).ToHashSet();

            // Pending room bookings
            if (has("Room.Approve") || has("Room.Manage") || has("SysAdmin.CarApproval"))
            {
                counts.PendingBookingNoti = _s1context.TrnBooking
                    .Count(b => b.booking_request_status == booking_request_status_type.pending
                        && activeRoomIds.Contains(b.meeting_room_id));
            }

            if (has("Car.Approve"))
            {
                int pending = 0;


                List<int> managedEmpIds = new();
                if (!string.IsNullOrEmpty(employeeId))
                {
                    var employee = _employeeLookup.GetEmployeeByCode(employeeId);
                    if (employee != null)
                        managedEmpIds = _employeeLookup.GetEmployeeIdsUnderApprover(employee.PersonId);
                }

                if (managedEmpIds.Any())
                {
                    pending = _s1context.TrnCarBooking.Count(b => b.car_booking_request_status == booking_request_status_type.pending
                        && activeCarIds.Contains(b.car_id)
                        && managedEmpIds.Contains(b.emp_id));

                    counts.CarNoti = pending;
                }

                if (has("Car.Manage"))
                {
                    int maintenance = has("Car.Manage")
                        ? GetMaintenanceCount(activeCars) : 0;

                    counts.CarMaintenance = maintenance;
                }

                // carAdminNoti — all pending + all not returned (admin-wide, no team filter)
                if (has("SysAdmin.CarApproval"))
                {
                    counts.CarAdminNoti =
                        _s1context.TrnCarBooking.Count(b => b.car_booking_request_status == booking_request_status_type.pending) +
                        _s1context.TrnCarBooking.Count(b => b.car_returned_date == null
                            && now > b.car_booking_to
                            && b.car_booking_request_status == booking_request_status_type.approved);
                }

                // adminNoti — module badge = sum of all System Admin item notis
                counts.AdminNoti = counts.CarAdminNoti;

                // Scrap checker
                if (has("Scrap.Check"))
                {
                    counts.ScrapPendingNoti = _s1context.TrnScrap
                        .Count(s => s.scrap_status == Models.Enums.scrap_status.pending);
                }

                // User's own overdue car bookings (everyone)
                if (currentEmpId > 0)
                {
                    counts.CountUserCarNotReturned = _s1context.TrnCarBooking
                        .Count(b => b.car_returned_date == null
                            && now > b.car_booking_to
                            && b.car_booking_request_status == booking_request_status_type.approved
                            && b.emp_id == currentEmpId);
                }     
            }
            return counts;
        }

        private int GetMaintenanceCount(List<Models.CarBooking.MasCarModel> activeCars)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var carIds = activeCars.Select(c => c.car_id).ToList();

            // Get latest mileage for each car
            var latestMileages = _s1context.TrnCarBooking
                .Where(b => carIds.Contains(b.car_id) && b.car_mileage_after > 0)
                .GroupBy(b => b.car_id)
                .Select(g => new { CarId = g.Key, MaxMileage = g.Max(b => b.car_mileage_after) })
                .ToDictionary(x => x.CarId, x => x.MaxMileage);

            var needsMaintenance = new HashSet<int>();

            foreach (var car in activeCars)
            {
                // Check date-based maintenance
                if (car.car_next_maintenance.HasValue && car.car_next_maintenance <= today)
                {
                    needsMaintenance.Add(car.car_id);
                    continue;
                }

                // Check mileage-based maintenance
                if (car.car_next_maintenance_mileage.HasValue
                    && latestMileages.TryGetValue(car.car_id, out var mileage)
                    && mileage >= car.car_next_maintenance_mileage)
                {
                    needsMaintenance.Add(car.car_id);
                }
            }

            return needsMaintenance.Count;
        }
    }
}

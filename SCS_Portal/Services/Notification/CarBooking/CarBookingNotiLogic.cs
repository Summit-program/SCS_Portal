using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.Notification.CarBooking
{
    // controller "CarBooking" — methods are the notification_action values for the Car module.
    public class CarBookingNotiLogic : INotiLogic
    {
        // carApprovalNoti — gated by Car.Approve (on the row); filters to the approver's own team.
        public int CarApproval(NotiContext ctx, IReadOnlyDictionary<string, int> computed)
        {
            List<int> managedEmpIds = new();
            if (!string.IsNullOrEmpty(ctx.EmployeeId))
            {
                var employee = ctx.EmployeeLookup.GetEmployeeByCode(ctx.EmployeeId);
                if (employee != null)
                    managedEmpIds = ctx.EmployeeLookup.GetEmployeeIdsUnderApprover(employee.PersonId);
            }

            if (!managedEmpIds.Any()) return 0;

            return ctx.S1.TrnCarBooking.Count(b =>
                b.car_booking_request_status == booking_request_status_type.pending
                && ctx.ActiveCarIds.Contains(b.car_id)
                && managedEmpIds.Contains(b.emp_id));
        }

        // carAdminNoti — gated by SysAdmin.CarApproval; all pending + overdue not-returned.
        public int CarAdmin(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            ctx.S1.TrnCarBooking.Count(b =>
                b.car_booking_request_status == booking_request_status_type.pending)
            + ctx.S1.TrnCarBooking.Count(b =>
                b.car_returned_date == null
                && ctx.Now > b.car_booking_to
                && b.car_booking_request_status == booking_request_status_type.approved);

        // carMaintenance — gated by Car.Manage; cars due by next-maintenance date or mileage.
        public int CarMaintenance(NotiContext ctx, IReadOnlyDictionary<string, int> computed)
        {
            var activeCars = ctx.ActiveCars;
            var today = DateOnly.FromDateTime(DateTime.Today);
            var carIds = activeCars.Select(c => c.car_id).ToList();

            // Latest recorded mileage per car
            var latestMileages = ctx.S1.TrnCarBooking
                .Where(b => carIds.Contains(b.car_id) && b.car_mileage_after > 0)
                .GroupBy(b => b.car_id)
                .Select(g => new { CarId = g.Key, MaxMileage = g.Max(b => b.car_mileage_after) })
                .ToDictionary(x => x.CarId, x => x.MaxMileage);

            var needsMaintenance = new HashSet<int>();
            foreach (var car in activeCars)
            {
                if (car.car_next_maintenance.HasValue && car.car_next_maintenance <= today)
                {
                    needsMaintenance.Add(car.car_id);
                    continue;
                }

                if (car.car_next_maintenance_mileage.HasValue
                    && latestMileages.TryGetValue(car.car_id, out var mileage)
                    && mileage >= car.car_next_maintenance_mileage)
                {
                    needsMaintenance.Add(car.car_id);
                }
            }

            return needsMaintenance.Count;
        }

        // countUserCarNotReturned — everyone (no row gate); the user's own overdue cars.
        public int UserCarNotReturned(NotiContext ctx, IReadOnlyDictionary<string, int> computed)
        {
            if (ctx.CurrentEmpId <= 0) return 0;

            return ctx.S1.TrnCarBooking.Count(b =>
                b.car_returned_date == null
                && ctx.Now > b.car_booking_to
                && b.car_booking_request_status == booking_request_status_type.approved
                && b.emp_id == ctx.CurrentEmpId);
        }

        // carNoti — module badge = sum of the Car module's item badges. Aggregate (order 100).
        public int CarTotal(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            computed.GetValueOrDefault("carApprovalNoti")
            + computed.GetValueOrDefault("carAdminNoti")
            + computed.GetValueOrDefault("carMaintenance");

        // adminNoti — system-admin badge = carAdminNoti. Aggregate (order 100).
        public int AdminTotal(NotiContext ctx, IReadOnlyDictionary<string, int> computed) =>
            computed.GetValueOrDefault("carAdminNoti");
    }
}

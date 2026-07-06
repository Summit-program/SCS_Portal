using SCS_Portal.Data;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.Notification
{
    /// <summary>
    /// Everything a notification handler needs, built once per request. Shared lookups
    /// (active cars/rooms) are computed lazily and cached so handlers don't re-query them.
    /// </summary>
    public sealed class NotiContext
    {
        public string? EmployeeId { get; }
        public int CurrentEmpId { get; }
        public HashSet<string> Perms { get; }
        public S1DigitalizeDBContext S1 { get; }
        public ApplicationDBContext Tiger { get; }
        public IEmployeeLookupService EmployeeLookup { get; }
        public DateTime Now { get; } = DateTime.Now;

        // System mode = email dispatch (no logged-in user): permission gates are treated as held,
        // so handlers produce the global count rather than a per-user one.
        public bool IsSystem { get; }

        public NotiContext(
            string? employeeId,
            HashSet<string> perms,
            S1DigitalizeDBContext s1,
            ApplicationDBContext tiger,
            IEmployeeLookupService employeeLookup,
            bool isSystem = false)
        {
            EmployeeId = employeeId;
            Perms = perms;
            S1 = s1;
            Tiger = tiger;
            EmployeeLookup = employeeLookup;
            IsSystem = isSystem;
            CurrentEmpId = int.TryParse(employeeId, out var id) ? id : 0;
        }

        public bool Has(string code) => IsSystem || Perms.Contains(code);

        private List<MasCarModel>? _activeCars;
        public List<MasCarModel> ActiveCars =>
            _activeCars ??= S1.MasCar.Where(c => c.car_isactive == true).ToList();

        private HashSet<int>? _activeCarIds;
        public HashSet<int> ActiveCarIds =>
            _activeCarIds ??= ActiveCars.Select(c => c.car_id).ToHashSet();

        private HashSet<int>? _activeRoomIds;
        public HashSet<int> ActiveRoomIds =>
            _activeRoomIds ??= S1.MasMeetingRoom
                .Where(r => r.meeting_room_isactive == true)
                .Select(r => r.meeting_room_id).ToHashSet();
    }
}

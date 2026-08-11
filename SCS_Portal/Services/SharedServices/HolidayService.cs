using Microsoft.Extensions.Caching.Memory;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.SharedServices
{
    public class HolidayService : IHolidayService
    {
        private readonly ApplicationDBContext _tigercontext;
        private readonly IMemoryCache _cache;

        public HolidayService(ApplicationDBContext tigercontext, IMemoryCache cache)
        {
            _tigercontext = tigercontext;
            _cache = cache;
        }

        public bool IsHoliday(DateOnly date) => GetHolidays(date.Year).ContainsKey(date);

        public bool IsDayOff(DateOnly date) => IsWeekend(date) || IsHoliday(date);

        public string? GetDayOffReason(DateOnly date)
        {
            if (IsWeekend(date)) return "เสาร์-อาทิตย์";
            return GetHolidays(date.Year).TryGetValue(date, out var note) ? note : null;
        }

        private static bool IsWeekend(DateOnly date) =>
            date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

        // One year of holidays is ~15 rows — load the whole year once instead of a query per lookup.
        private Dictionary<DateOnly, string> GetHolidays(int year) =>
            _cache.GetOrCreate($"{AppConstants.CacheKeys.TigerHRHolidays}_{year}", entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(12);

                var from = new DateTime(year, 1, 1);
                var to = new DateTime(year + 1, 1, 1);

                return _tigercontext.TAM_Holiday
                    .Where(h => h.Holiday_Date != null && h.Holiday_Date >= from && h.Holiday_Date < to)
                    .Select(h => new { h.Holiday_Date, h.Holiday_Note })
                    .ToList()
                    // A date can appear on more than one ID_PlateHoliday (calendar) — still one day off.
                    // Prefer a row that actually has a note; some plate rows carry a blank one.
                    .GroupBy(h => DateOnly.FromDateTime(h.Holiday_Date!.Value))
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(x => x.Holiday_Note).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "วันหยุด");
            })!;
    }
}

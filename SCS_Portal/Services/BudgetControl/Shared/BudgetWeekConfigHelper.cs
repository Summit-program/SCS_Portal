namespace SCS_Portal.Services.BudgetControl.Shared
{
    /// <summary>
    /// The rules for the four week ranges stamped onto one budget month, shared by OT
    /// ("Set Weeks" on OTDashboard) and Sale &amp; PD Plan (SaveBudgetWeekConfig).
    /// </summary>
    /// <remarks>
    /// Both features let Accounting draw the same four ranges over the same month, so they
    /// label, count and validate them identically — a week that is legal on one screen has to
    /// be legal on the other. Kept outside both services because it belongs to neither: it was
    /// previously a set of private statics on the OT side that the PD Plan side reached into
    /// through the shared partial class, which is the coupling this module is being split to
    /// remove.
    /// </remarks>
    internal static class BudgetWeekConfigHelper
    {
        /// <summary>Display label for one week's range, e.g. "1–12 Jul". Empty when unset.</summary>
        public static string BuildWeekLabel(DateTime? start, DateTime? end)
        {
            if (start == null || end == null) return string.Empty;
            var fmt = new System.Globalization.CultureInfo("en-US");
            var startMonth = fmt.DateTimeFormat.GetAbbreviatedMonthName(start.Value.Month);
            var endMonth   = fmt.DateTimeFormat.GetAbbreviatedMonthName(end.Value.Month);

            // A week that straddles a month boundary needs both month names to stay unambiguous.
            return start.Value.Month == end.Value.Month
                ? $"{start.Value.Day}–{end.Value.Day} {startMonth}"
                : $"{start.Value.Day} {startMonth} – {end.Value.Day} {endMonth}";
        }

        /// <summary>Inclusive day count of a range — 0 when the week hasn't been configured yet.</summary>
        public static int CountDays(DateTime? start, DateTime? end)
        {
            if (start == null || end == null || end < start) return 0;
            return (end.Value.Date - start.Value.Date).Days + 1;
        }

        /// <summary>
        /// Each range is sane, sits inside the month, and no two overlap.
        /// </summary>
        public static (bool valid, string error) Validate(
            IEnumerable<(int WeekNo, DateTime? StartDate, DateTime? EndDate)> weeks, int year, int month)
        {
            if (year < 2000 || month < 1 || month > 12)
                return (false, "Invalid budget period.");

            var rows       = weeks.ToList();
            var monthStart = new DateTime(year, month, 1);
            var monthEnd   = monthStart.AddMonths(1).AddDays(-1);

            foreach (var r in rows)
            {
                if (r.WeekNo < 1 || r.WeekNo > 4)
                    return (false, $"Invalid week number: {r.WeekNo}.");

                // Both blank = week intentionally cleared. One blank = half-entered range.
                if (r.StartDate == null && r.EndDate == null) continue;
                if (r.StartDate == null || r.EndDate == null)
                    return (false, $"Week {r.WeekNo}: both a start and an end date are required.");

                if (r.EndDate.Value.Date < r.StartDate.Value.Date)
                    return (false, $"Week {r.WeekNo}: the end date must not be before the start date.");

                if (r.StartDate.Value.Date < monthStart || r.EndDate.Value.Date > monthEnd)
                {
                    // Fixed culture — a Thai request culture would otherwise print the Buddhist year.
                    var period = monthStart.ToString("MMM yyyy", new System.Globalization.CultureInfo("en-US"));
                    return (false, $"Week {r.WeekNo}: the dates must fall inside {period}.");
                }
            }

            var ranges = rows
                .Where(r => r.StartDate != null && r.EndDate != null)
                .OrderBy(r => r.StartDate!.Value)
                .ToList();

            for (int i = 1; i < ranges.Count; i++)
            {
                if (ranges[i].StartDate!.Value.Date <= ranges[i - 1].EndDate!.Value.Date)
                    return (false, $"Week {ranges[i - 1].WeekNo} and week {ranges[i].WeekNo} overlap.");
            }

            return (true, string.Empty);
        }

        /// <summary>
        /// The date part with its Kind stripped, which is what these columns store — a Kind-carrying
        /// value would otherwise be shifted on the way into the database.
        /// </summary>
        public static DateTime? AsUnspecified(DateTime? value) =>
            value.HasValue ? DateTime.SpecifyKind(value.Value.Date, DateTimeKind.Unspecified) : null;
    }
}

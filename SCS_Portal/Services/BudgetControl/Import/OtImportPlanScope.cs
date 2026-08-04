namespace SCS_Portal.Services.BudgetControl
{
    /// <summary>
    /// Which Plan figures the imported sheet actually carried.
    ///
    /// The "OT yy" sheet is filled in as the year goes: a period the workbook has not laid out
    /// yet has no weekly blocks at all, and a blank block parses as 0. Writing those zeroes
    /// would wipe the weekly plan HR keyed into the dashboard, so — exactly like
    /// <see cref="OtImportActualScope"/> does for Actual — a week the sheet said nothing about
    /// is skipped rather than zeroed.
    /// </summary>
    public sealed class OtImportPlanScope
    {
        /// Index 0–3 = Wk1–Wk4.
        public bool[] Week { get; init; } = new bool[4];

        /// The monthly PLAN block (Man / Man-Plan-OT / Hrs / Baht).
        public bool Month { get; init; }

        public bool AnyWeek => Week.Any(x => x);
        public bool None => !AnyWeek && !Month;
    }

    public partial class BudgetControlService
    {
        /// Derived from the parsed rows rather than stored on the preview, so the confirm step
        /// re-decides from the numbers themselves instead of trusting a flag the client echoed back.
        public static OtImportPlanScope ResolveOtImportPlanScope(IReadOnlyList<OtImportRow> rows)
        {
            var week = new bool[4];

            for (int i = 0; i < 4; i++)
            {
                week[i] = rows.Any(r => r.WeekPlanMan[i]    != 0
                                     || r.WeekPlanOtMan[i]  != 0
                                     || r.WeekPlanHours[i]  != 0m
                                     || r.WeekPlanAmount[i] != 0m);
            }

            return new OtImportPlanScope
            {
                Week  = week,
                Month = rows.Any(r => r.MonthPlanMan   != 0
                                   || r.MonthPlanOtMan != 0
                                   || r.MonthPlanHours  != 0m
                                   || r.MonthPlanAmount != 0m)
            };
        }
    }
}

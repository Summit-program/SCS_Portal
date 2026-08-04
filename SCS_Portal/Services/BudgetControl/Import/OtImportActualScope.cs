using System.Collections.Generic;
using System.Linq;

namespace SCS_Portal.Services.BudgetControl
{
    /// <summary>
    /// Which Actual figures the workbook actually carried for a period.
    ///
    /// The budget workbook keeps its Actual columns empty until the month closes, and an empty
    /// cell reads as 0 — so an import run mid-month used to stamp zeroes over whatever HR had
    /// already keyed into the dashboard. Every Actual block is therefore treated as "not
    /// provided" unless at least one department carries a non-zero figure in it, and the
    /// importer skips writing the ones that weren't.
    ///
    /// Trade-off: a period whose actuals are genuinely all zero is skipped too, so figures
    /// already in the portal stay until they are cleared in the dashboard. That is the safer
    /// direction — an import can no longer destroy data it has nothing to replace it with.
    ///
    /// Monthly Man and monthly Hrs/Baht are tracked apart because the sheet fills them from
    /// different places: Man/Avg Man are typed in, while Hrs and Baht are formulas summing the
    /// weekly Actual columns, so they read 0 for as long as those weeks are blank.
    /// </summary>
    public sealed class OtImportActualScope
    {
        /// Index 0–3 = Wk1–Wk4.
        public bool[] Week { get; init; } = new bool[4];

        /// Monthly Actual Man / Avg Man.
        public bool MonthMan { get; init; }

        /// Monthly Actual Hrs / Baht.
        public bool MonthAmount { get; init; }

        public bool AnyWeek => Week.Any(x => x);
        public bool None => !AnyWeek && !MonthMan && !MonthAmount;
    }

    public partial class BudgetControlService
    {
        /// Derived from the parsed rows rather than stored on the preview, so the confirm step
        /// re-decides from the numbers themselves instead of trusting a flag the client echoed back.
        public static OtImportActualScope ResolveOtImportActualScope(IReadOnlyList<OtImportRow> rows)
        {
            var week = new bool[4];

            for (int i = 0; i < 4; i++)
            {
                week[i] = rows.Any(r => r.WeekActualMan[i]    != 0
                                     || r.WeekActualHours[i]  != 0m
                                     || r.WeekActualAmount[i] != 0m);
            }

            return new OtImportActualScope
            {
                Week        = week,
                MonthMan    = rows.Any(r => r.MonthActualMan != 0 || r.MonthActualAvgMan != 0m),
                MonthAmount = rows.Any(r => r.MonthActualHours != 0m || r.MonthActualAmount != 0m)
            };
        }
    }
}

using SCS_Portal.Data;
using SCS_Portal.Models.BudgetControl;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.BudgetControl.Ot
{
    public partial class OtService : IOtService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IEmployeeLookupService _employeeLookup;

        public OtService(S1DigitalizeDBContext s1context, IEmployeeLookupService employeeLookup)
        {
            _s1context = s1context;
            _employeeLookup = employeeLookup;
        }

        // Man / Man-Plan-OT are a headcount, not a running total: the month carries the figure
        // of its LAST week that reports one (a dept staffed 52,52,52,53 ends the month at 53,
        // not 209). Hrs/Baht are the opposite — those really do sum across the weeks.
        private static int LastWeekHeadcount(IEnumerable<TrnOTWeekModel> weeks, Func<TrnOTWeekModel, int?> pick)
            => weeks.Where(w => (pick(w) ?? 0) != 0)
                    .OrderBy(w => w.ot_week_no)
                    .Select(pick)
                    .LastOrDefault() ?? 0;

        /// <summary>
        /// A month's headcount figure, which the weeks may seed but must never overwrite.
        /// The "OT yy" sheet types Man / Man-Plan-OT straight into the monthly block (Aug's
        /// LO/LP are constants) and repeats the same headcount in each week, while only the
        /// monthly Hrs/Baht are week formulas (LQ = <c>=KC+KM+KW+LG</c>). So the import owns
        /// these columns; a month that has never carried one — keyed through the dashboard
        /// with no workbook behind it — takes the weeks' headcount once so the Monthly tab
        /// isn't blank, and keeps it from then on.
        /// </summary>
        private static int? SeedMonthHeadcount(int? current, IEnumerable<TrnOTWeekModel> weeks,
                                               Func<TrnOTWeekModel, int?> pick)
        {
            if (current is not (null or 0)) return current;
            var seed = LastWeekHeadcount(weeks, pick);
            return seed != 0 ? seed : current;
        }
    }
}

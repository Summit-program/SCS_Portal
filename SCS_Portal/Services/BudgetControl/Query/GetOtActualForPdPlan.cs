using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl
{
    // Actual OT amount (Baht) for the requested budget period, summed across every
    // department — feeds PD Plan's bare "OT" row (5.3 Sale & Admin expenses) so it no
    // longer needs to be re-keyed from the OT sheet by hand.
    //
    // Direct labor-OT / Indirect labor-OT (5.2) are NOT covered here — splitting OT by
    // labor type needs a GL-group mapping that doesn't exist yet (planned separately);
    // those two rows stay manual for now.
    public class OtActualBucket
    {
        public decimal? W1 { get; set; }
        public decimal? W2 { get; set; }
        public decimal? W3 { get; set; }
        public decimal? W4 { get; set; }
        public decimal? M  { get; set; }
    }

    public partial class BudgetControlService
    {
        public async Task<OtActualBucket> GetOtActualForPdPlanAsync(int year, int month)
        {
            var months = await _s1context.TrnOTMonth
                .AsNoTracking()
                .Where(m => m.ot_month_budget_year == year && m.ot_month_budget_month == month)
                .ToListAsync();

            if (months.Count == 0) return new OtActualBucket();

            var monthIds = months.Select(m => m.ot_month_id).ToList();

            var weeks = await _s1context.TrnOTWeek
                .AsNoTracking()
                .Where(w => monthIds.Contains(w.ot_month_id))
                .ToListAsync();

            decimal? SumWeek(int weekNo) =>
                weeks.Where(w => w.ot_week_no == weekNo).Sum(w => w.ot_week_actual_amount ?? 0m);

            return new OtActualBucket
            {
                W1 = SumWeek(1),
                W2 = SumWeek(2),
                W3 = SumWeek(3),
                W4 = SumWeek(4),
                M  = months.Sum(m => m.ot_month_actual_amount ?? 0m)
            };
        }
    }
}

using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.History
{
    public class BudgetHistoryParams
    {
        public string TargetType { get; set; } = string.Empty;
        public int Year { get; set; }
        public int Month { get; set; }
        public int? WeekNo { get; set; }
        public int? BudgetItemId { get; set; }
        public int? BudgetItemRowR { get; set; }
        public int? MapGlDeptId { get; set; }
    }

    public class BudgetHistoryEntry
    {
        public int VersionNo { get; set; }
        public string VersionType { get; set; } = string.Empty;
        public decimal? PlanAmount { get; set; }
        public string? Remark { get; set; }
        public bool IsCurrent { get; set; }
        public string? ChangedBy { get; set; }
        public DateTime? ChangedDate { get; set; }
    }

    public class BudgetHistoryResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string TargetLabel { get; set; } = string.Empty;
        public List<BudgetHistoryEntry> Entries { get; set; } = new();
    }

    public partial class BudgetHistoryService
    {
        public async Task<BudgetHistoryResponse> GetBudgetHistoryAsync(
            BudgetHistoryParams p,
            string employeeId,
            bool afAuth)
        {
            if (p.Year is < 2000 or > 2100 || p.Month is < 1 or > 12)
                return Failure("Invalid budget period.");

            return p.TargetType.Trim().ToLowerInvariant() switch
            {
                "expense" => await GetExpenseHistoryAsync(p, employeeId, afAuth),
                "pd-week" => await GetPdWeekHistoryAsync(p),
                "pd-month" => await GetPdMonthHistoryAsync(p),
                _ => Failure("Unsupported history type.")
            };
        }

        private async Task<BudgetHistoryResponse> GetExpenseHistoryAsync(
            BudgetHistoryParams p,
            string employeeId,
            bool afAuth)
        {
            if (p.MapGlDeptId is null or <= 0)
                return Failure("Invalid expense history target.");

            var mapping = await _s1context.MasMapGlDept
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.map_gl_dept_id == p.MapGlDeptId.Value);

            if (mapping == null)
                return Failure("Expense history target was not found.");

            if (!afAuth)
            {
                var (deptCode, _, _) = await _scope.GetPersonDeptCodeAsync(employeeId);
                if (string.IsNullOrWhiteSpace(deptCode) ||
                    !string.Equals(mapping.dept_cmb2code?.Trim(), deptCode.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return Failure("Expense history target was not found.");
                }
            }

            var expense = await _s1context.TrnExpenses
                .AsNoTracking()
                .Where(x => x.expense_year == p.Year &&
                            x.expense_month == p.Month &&
                            x.map_gl_dept_id == p.MapGlDeptId.Value)
                .OrderByDescending(x => x.expense_id)
                .FirstOrDefaultAsync();

            var response = Success(
                $"{mapping.account_code} - {new DateTime(p.Year, p.Month, 1).ToString("MMM yyyy", CultureInfo.InvariantCulture)}");

            if (expense == null)
                return response;

            response.Entries = await _s1context.TrnExpenseVersion
                .AsNoTracking()
                .Where(x => x.expense_id == expense.expense_id)
                .OrderByDescending(x => x.expense_version_no ?? 0)
                .ThenByDescending(x => x.expense_version_id)
                .Select(x => new BudgetHistoryEntry
                {
                    VersionNo = x.expense_version_no ?? 0,
                    VersionType = x.expense_version_type ?? string.Empty,
                    PlanAmount = x.expense_version_amount,
                    Remark = x.expense_version_remark,
                    IsCurrent = x.expense_version_iscurrent,
                    ChangedBy = x.created_by,
                    ChangedDate = x.created_date
                })
                .ToListAsync();

            return response;
        }

        private async Task<BudgetHistoryResponse> GetPdWeekHistoryAsync(BudgetHistoryParams p)
        {
            if (p.BudgetItemId is null or <= 0 ||
                p.BudgetItemRowR is null ||
                p.WeekNo is < 1 or > 4)
            {
                return Failure("Invalid PD Plan week history target.");
            }

            var weekNo = p.WeekNo.GetValueOrDefault();

            var (itemName, monthRow) = await ResolvePdMonthAsync(p);
            var response = Success(
                $"{itemName} - Week {weekNo} - {new DateTime(p.Year, p.Month, 1).ToString("MMM yyyy", CultureInfo.InvariantCulture)}");

            if (monthRow == null)
                return response;

            var week = await _s1context.TrnBudgetWeek
                .AsNoTracking()
                .Where(x => x.budget_month_id == monthRow.budget_month_id &&
                            x.budget_week_no == weekNo)
                .OrderByDescending(x => x.budget_week_id)
                .FirstOrDefaultAsync();

            if (week == null)
                return response;

            response.Entries = await _s1context.TrnBudgetWeekVersion
                .AsNoTracking()
                .Where(x => x.budget_week_id == week.budget_week_id)
                .OrderByDescending(x => x.budget_week_version_no)
                .ThenByDescending(x => x.budget_week_version_id)
                .Select(x => new BudgetHistoryEntry
                {
                    VersionNo = x.budget_week_version_no,
                    VersionType = x.budget_week_version_type ?? string.Empty,
                    PlanAmount = x.budget_week_version_plan,
                    Remark = x.budget_week_version_remark,
                    IsCurrent = x.budget_week_version_iscurrent,
                    ChangedBy = x.created_by,
                    ChangedDate = x.created_date
                })
                .ToListAsync();

            return response;
        }

        private async Task<BudgetHistoryResponse> GetPdMonthHistoryAsync(BudgetHistoryParams p)
        {
            if (p.BudgetItemId is null or <= 0 || p.BudgetItemRowR is null)
                return Failure("Invalid PD Plan month history target.");

            var (itemName, monthRow) = await ResolvePdMonthAsync(p);
            var response = Success(
                $"{itemName} - Month Total - {new DateTime(p.Year, p.Month, 1).ToString("MMM yyyy", CultureInfo.InvariantCulture)}");

            if (monthRow == null)
                return response;

            response.Entries = await _s1context.TrnBudgetMonthVersion
                .AsNoTracking()
                .Where(x => x.budget_month_id == monthRow.budget_month_id)
                .OrderByDescending(x => x.budget_month_version_no)
                .ThenByDescending(x => x.budget_month_version_id)
                .Select(x => new BudgetHistoryEntry
                {
                    VersionNo = x.budget_month_version_no,
                    VersionType = x.budget_month_version_type ?? string.Empty,
                    PlanAmount = x.budget_month_version_plan,
                    Remark = x.budget_month_version_remark,
                    IsCurrent = x.budget_month_version_iscurrent,
                    ChangedBy = x.created_by,
                    ChangedDate = x.created_date
                })
                .ToListAsync();

            return response;
        }

        private async Task<(string ItemName, Models.BudgetControl.TrnBudgetMonthModel? Month)>
            ResolvePdMonthAsync(BudgetHistoryParams p)
        {
            var itemId = p.BudgetItemId.GetValueOrDefault();
            var rowR = p.BudgetItemRowR.GetValueOrDefault();

            var itemName = await _s1context.MasBudgetItem
                .AsNoTracking()
                .Where(x => x.budget_item_id == itemId)
                .Select(x => x.budget_item_name)
                .FirstOrDefaultAsync();

            if (string.IsNullOrWhiteSpace(itemName))
                itemName = $"Budget Item {itemId}";

            var month = await _s1context.TrnBudgetMonth
                .AsNoTracking()
                .Where(x => x.budget_year == p.Year &&
                            x.budget_month_no == p.Month &&
                            x.budget_item_id == itemId &&
                            x.budget_item_row_r == rowR)
                .OrderByDescending(x => x.budget_month_id)
                .FirstOrDefaultAsync();

            return (itemName, month);
        }

        private static BudgetHistoryResponse Success(string targetLabel) => new()
        {
            Success = true,
            TargetLabel = targetLabel
        };

        private static BudgetHistoryResponse Failure(string message) => new()
        {
            Success = false,
            Message = message
        };
    }
}

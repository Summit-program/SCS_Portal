using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public class CreateExpensesPlan
    {
        public int Year { get; set; }
        public List<CreateExpensesPlanItem> Items { get; set; } = new();
    }

    public class CreateExpensesPlanItem
    {
        public int MapGlDeptId { get; set; }

        public decimal Month1 { get; set; }
        public decimal Month2 { get; set; }
        public decimal Month3 { get; set; }
        public decimal Month4 { get; set; }
        public decimal Month5 { get; set; }
        public decimal Month6 { get; set; }
        public decimal Month7 { get; set; }
        public decimal Month8 { get; set; }
        public decimal Month9 { get; set; }
        public decimal Month10 { get; set; }
        public decimal Month11 { get; set; }
        public decimal Month12 { get; set; }

        public string? Month1Remark { get; set; }
        public string? Month2Remark { get; set; }
        public string? Month3Remark { get; set; }
        public string? Month4Remark { get; set; }
        public string? Month5Remark { get; set; }
        public string? Month6Remark { get; set; }
        public string? Month7Remark { get; set; }
        public string? Month8Remark { get; set; }
        public string? Month9Remark { get; set; }
        public string? Month10Remark { get; set; }
        public string? Month11Remark { get; set; }
        public string? Month12Remark { get; set; }
    }

    public partial class ExpensesService
    {
        public async Task<(bool success, string message)> CreateExpensesPlanAsync(
            CreateExpensesPlan request,
            string employeeId)
        {
            try
            {
                var (loginDeptCode, _, _) = await _scope.GetPersonDeptCodeAsync(employeeId);
                if (string.IsNullOrWhiteSpace(loginDeptCode))
                {
                    return (false, "Your department could not be identified.");
                }

                if (request.Year <= 0)
                {
                    return (false, "ปีไม่ถูกต้อง");
                }

                if (await IsExpensePlanFrozenAsync(request.Year))
                {
                    return (false, "The Annual Plan is frozen for this Budget Year. Please use Revision.");
                }

                if (request.Items == null || request.Items.Count == 0)
                {
                    return (false, "ไม่มีข้อมูลสำหรับบันทึก");
                }

                var mapGlDeptIds = request.Items
                    .Select(x => x.MapGlDeptId)
                    .Distinct()
                    .ToList();

                var maps = await _s1context.MasMapGlDept
                    .AsNoTracking()
                    .Where(x => mapGlDeptIds.Contains(x.map_gl_dept_id))
                    .ToListAsync();

                if (maps.Count != mapGlDeptIds.Count)
                {
                    return (false, "พบ GL mapping ที่ไม่ถูกต้อง");
                }

                var invalidMap = maps.FirstOrDefault(x =>
                    !x.map_gl_dept_isactive ||
                    x.dept_cmb2code != loginDeptCode);

                if (invalidMap != null)
                {
                    return (false, "ไม่สามารถบันทึกแผนของแผนกอื่นได้");
                }

                var existingExpenses = await _s1context.TrnExpenses
                    .Where(x => x.expense_isactive)
                    .Where(x => x.expense_year == request.Year)
                    .Where(x => x.expense_month >= 1 && x.expense_month <= 12)
                    .Where(x => mapGlDeptIds.Contains(x.map_gl_dept_id))
                    .ToListAsync();

                var existingDict = existingExpenses
                    .GroupBy(x => new { x.map_gl_dept_id, x.expense_month })
                    .ToDictionary(
                        g => (g.Key.map_gl_dept_id, g.Key.expense_month),
                        g => g.OrderByDescending(x => x.expense_id).First()
                    );

                var yearFreezeRows = await _s1context.TrnExpenses
                    .AsNoTracking()
                    .Where(x => x.expense_isactive)
                    .Where(x => x.expense_year == request.Year)
                    .Where(x => x.expense_month >= 1 && x.expense_month <= 12)
                    .Select(x => new
                    {
                        Month = x.expense_month,
                        IsFrozen = x.expense_isfrozen,
                        FrozenBy = x.frozen_by,
                        FrozenDate = x.frozen_date
                    })
                    .ToListAsync();

                var frozenMonthStates = yearFreezeRows
                    .GroupBy(x => x.Month)
                    .Where(g => g.All(x => x.IsFrozen))
                    .ToDictionary(
                        g => g.Key,
                        g =>
                        {
                            var auditRow = g
                                .OrderByDescending(x => x.FrozenDate)
                                .First();

                            return (
                                FrozenBy: auditRow.FrozenBy,
                                FrozenDate: auditRow.FrozenDate
                            );
                        }
                    );

                var previousYear = request.Year - 1;
                var previousActualRows = await _s1context.TrnExpenses
                    .AsNoTracking()
                    .Where(x => x.expense_isactive)
                    .Where(x => x.expense_year == previousYear)
                    .Where(x => x.expense_month >= 1 && x.expense_month <= 12)
                    .Where(x => mapGlDeptIds.Contains(x.map_gl_dept_id))
                    .Select(x => new
                    {
                        x.map_gl_dept_id,
                        x.expense_month,
                        ActualAmount = x.expense_actual_freeze ?? x.expense_actual
                    })
                    .ToListAsync();

                var previousActualDict = previousActualRows
                    .GroupBy(x => new { x.map_gl_dept_id, x.expense_month })
                    .ToDictionary(
                        g => (g.Key.map_gl_dept_id, g.Key.expense_month),
                        g => g.Sum(x => x.ActualAmount)
                    );

                var now = DateTime.Now;
                var touchedExpenses = new List<TrnExpenseModel>();
                var remarkDict = new Dictionary<(int MapGlDeptId, int Month), string?>();
                var commentRequiredFields = new List<string>();

                foreach (var item in request.Items)
                {
                    var currentMap = maps.FirstOrDefault(x => x.map_gl_dept_id == item.MapGlDeptId);
                    var accountCode = currentMap?.account_code ?? "";
                    var deptCode = currentMap?.dept_cmb2code ?? "";

                    foreach (var monthValue in GetPlanMonthValues(item))
                    {
                        var month = monthValue.Month;
                        var planAmount = monthValue.Amount;
                        var planRemark = monthValue.Remark?.Trim();

                        if (planAmount < 0)
                        {
                            return (false, $"ยอด Plan เดือน {month} ห้ามติดลบ");
                        }

                        var hasPreviousActual = previousActualDict.TryGetValue((item.MapGlDeptId, month), out var previousActual);
                        var isNewPlanAmount = (!hasPreviousActual || previousActual == 0) && planAmount > 0;
                        var isOverFivePercent = hasPreviousActual && previousActual != 0 && IsOverFivePercent(planAmount, previousActual);
                        var needComment = isNewPlanAmount || isOverFivePercent;
                        if (needComment && string.IsNullOrWhiteSpace(planRemark))
                        {
                            commentRequiredFields.Add($"{accountCode},{deptCode},{month}");
                            continue;
                        }
                    }

                    remarkDict[(item.MapGlDeptId, 1)] = item.Month1Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 2)] = item.Month2Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 3)] = item.Month3Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 4)] = item.Month4Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 5)] = item.Month5Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 6)] = item.Month6Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 7)] = item.Month7Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 8)] = item.Month8Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 9)] = item.Month9Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 10)] = item.Month10Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 11)] = item.Month11Remark?.Trim();
                    remarkDict[(item.MapGlDeptId, 12)] = item.Month12Remark?.Trim();

                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 1, item.MapGlDeptId, item.Month1, item.Month1Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 2, item.MapGlDeptId, item.Month2, item.Month2Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 3, item.MapGlDeptId, item.Month3, item.Month3Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 4, item.MapGlDeptId, item.Month4, item.Month4Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 5, item.MapGlDeptId, item.Month5, item.Month5Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 6, item.MapGlDeptId, item.Month6, item.Month6Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 7, item.MapGlDeptId, item.Month7, item.Month7Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 8, item.MapGlDeptId, item.Month8, item.Month8Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 9, item.MapGlDeptId, item.Month9, item.Month9Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 10, item.MapGlDeptId, item.Month10, item.Month10Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 11, item.MapGlDeptId, item.Month11, item.Month11Remark, employeeId, now));
                    touchedExpenses.Add(await UpsertExpensePlanAsync(existingDict, frozenMonthStates, request.Year, 12, item.MapGlDeptId, item.Month12, item.Month12Remark, employeeId, now));
                }

                if (commentRequiredFields.Any())
                {
                    return (
                        false,
                        $"PLAN_COMMENT_REQUIRED_LIST|{string.Join(";", commentRequiredFields)}|กรุณาใส่ Comment ในช่องที่ถูกไฮไลต์สีแดง"
                    );
                }

                await _s1context.SaveChangesAsync();

                await SyncOriginalExpenseVersionsAsync(touchedExpenses, remarkDict, employeeId, now);

                await _s1context.SaveChangesAsync();

                return (true, "บันทึกแผนเรียบร้อยแล้ว");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        private async Task<TrnExpenseModel> UpsertExpensePlanAsync(
            Dictionary<(int MapGlDeptId, int Month), TrnExpenseModel> existingDict,
            IReadOnlyDictionary<int, (string? FrozenBy, DateTime? FrozenDate)> frozenMonthStates,
            int year,
            int month,
            int mapGlDeptId,
            decimal planAmount,
            string? remark,
            string employeeId,
            DateTime now)
        {
            remark = remark?.Trim();
            if (existingDict.TryGetValue((mapGlDeptId, month), out var expense))
            {
                expense.expense_plan = planAmount;
                expense.modified_by = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                expense.modified_date = DateTimeHelper.NowUnspecified;

                return expense;
            }

            var inheritMonthFreeze = frozenMonthStates.TryGetValue(month, out var freezeState);

            var newExpense = new TrnExpenseModel
            {
                expense_year = year,
                expense_month = month,
                map_gl_dept_id = mapGlDeptId,
                expense_plan = planAmount,
                expense_actual = 0,
                expense_actual_freeze = inheritMonthFreeze ? 0 : null,
                expense_isfrozen = inheritMonthFreeze,
                frozen_by = inheritMonthFreeze ? freezeState.FrozenBy : null,
                frozen_date = inheritMonthFreeze ? freezeState.FrozenDate : null,
                expense_isactive = true,
                created_by = employeeId,
                created_date = DateTimeHelper.NowUnspecified,
            };

            await _s1context.TrnExpenses.AddAsync(newExpense);
            existingDict[(mapGlDeptId, month)] = newExpense;

            return newExpense;
        }

        private async Task SyncOriginalExpenseVersionsAsync(
            List<TrnExpenseModel> expenses,
            Dictionary<(int MapGlDeptId, int Month), string?> remarkDict,
            string employeeId,
            DateTime now)
        {
            var expenseDict = expenses
                .Where(x => x.expense_id > 0)
                .GroupBy(x => x.expense_id)
                .ToDictionary(
                    g => g.Key,
                    g => g.First()
                );

            if (expenseDict.Count == 0)
            {
                return;
            }

            var expenseIds = expenseDict.Keys.ToList();

            var versions = await _s1context.TrnExpenseVersion
                .Where(x => expenseIds.Contains(x.expense_id))
                .ToListAsync();

            var versionDict = versions
                .GroupBy(x => x.expense_id)
                .ToDictionary(
                    g => g.Key,
                    g => g.ToList()
                );

            foreach (var expense in expenseDict.Values)
            {
                versionDict.TryGetValue(expense.expense_id, out var expenseVersions);

                expenseVersions ??= new List<TrnExpenseVersionModel>();

                var hasRevision = expenseVersions
                    .Any(x => x.expense_version_type == "Revision");

                var original = expenseVersions
                    .Where(x => x.expense_version_type == "Original")
                    .OrderBy(x => x.expense_version_no)
                    .FirstOrDefault();
                remarkDict.TryGetValue((expense.map_gl_dept_id, expense.expense_month), out var originalRemark);
                originalRemark = originalRemark?.Trim();
                if (original == null)
                {
                    var newOriginal = new TrnExpenseVersionModel
                    {
                        expense_id = expense.expense_id,
                        expense_version_amount = expense.expense_plan,
                        expense_version_type = "Original",
                        expense_version_remark = originalRemark,
                        expense_version_iscurrent = !hasRevision,
                        expense_version_no = 1,
                        created_by = employeeId,
                        created_date = DateTimeHelper.NowUnspecified,
                        modified_by = await _employeeLookup.GetEmployeeNameAsync(employeeId),
                        modified_date = DateTimeHelper.NowUnspecified
                    };

                    _s1context.TrnExpenseVersion.Add(newOriginal);
                    continue;
                }

                if (hasRevision)
                {
                    original.expense_version_remark = originalRemark;
                    original.modified_by = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                    original.modified_date = DateTimeHelper.NowUnspecified;
                    if (original.expense_version_iscurrent)
                    {
                        original.expense_version_iscurrent = false;
                    }

                    continue;
                }

                original.expense_version_amount = expense.expense_plan;
                original.expense_version_remark = originalRemark;
                original.expense_version_iscurrent = true;
                original.modified_by = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                original.modified_date = DateTimeHelper.NowUnspecified;
            }
        }

        private static List<(int Month, decimal Amount, string? Remark)> GetPlanMonthValues(CreateExpensesPlanItem item)
        {
            return new List<(int Month, decimal Amount, string? Remark)>
            {
                (1, item.Month1, item.Month1Remark),
                (2, item.Month2, item.Month2Remark),
                (3, item.Month3, item.Month3Remark),
                (4, item.Month4, item.Month4Remark),
                (5, item.Month5, item.Month5Remark),
                (6, item.Month6, item.Month6Remark),
                (7, item.Month7, item.Month7Remark),
                (8, item.Month8, item.Month8Remark),
                (9, item.Month9, item.Month9Remark),
                (10, item.Month10, item.Month10Remark),
                (11, item.Month11, item.Month11Remark),
                (12, item.Month12, item.Month12Remark)
            };
        }
        private static bool IsOverFivePercent(decimal planAmount, decimal previousActual)
        {
            if (previousActual == 0)
            {
                return planAmount != 0;
            }

            var diffPercent = Math.Abs(planAmount - previousActual) / Math.Abs(previousActual);

            return diffPercent > 0.05m;
        }
    }
}

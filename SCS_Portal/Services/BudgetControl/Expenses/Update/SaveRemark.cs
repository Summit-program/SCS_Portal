using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public class SaveRemarkRequest
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public string? Remark { get; set; }
    }

    public partial class ExpensesService
    {
        /// <summary>
        /// Saves (or clears) the comment/remark on an expense row.
        /// Maps to the inline-editable Comment column in the Expenses table.
        /// </summary>
        public async Task<(bool success, string message)> SaveRemarkAsync(
            int expenseId,
            int mapGlDeptId,
            int year,
            int month,
            string? remark,
            string employeeId,
            bool afAuth)
        {
            try
            {
                if (year <= 0 || month < 1 || month > 12 || mapGlDeptId <= 0)
                {
                    return (false, "Invalid expense month or GL mapping.");
                }

                if (!await IsExpenseMonthFrozenAsync(year, month))
                {
                    return (false, "Actual Comments are available after Monthly Freeze.");
                }

                var mapping = await _s1context.MasMapGlDept
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.map_gl_dept_id == mapGlDeptId &&
                        x.map_gl_dept_isactive);

                if (mapping == null)
                {
                    return (false, "GL department mapping not found.");
                }

                if (!afAuth)
                {
                    var (deptCode, _, _) = await _scope.GetPersonDeptCodeAsync(employeeId);
                    if (string.IsNullOrWhiteSpace(deptCode) ||
                        !string.Equals(
                            mapping.dept_cmb2code,
                            deptCode,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return (false, "You cannot comment on another department.");
                    }
                }

                TrnExpenseModel? model = null;

                if (expenseId > 0)
                {
                    model = await _s1context.TrnExpenses
                        .FirstOrDefaultAsync(e =>
                            e.expense_id == expenseId &&
                            e.expense_isactive);

                    if (model == null ||
                        model.expense_year != year ||
                        model.expense_month != month ||
                        model.map_gl_dept_id != mapGlDeptId)
                    {
                        return (false, "Expense record does not match the selected month and GL.");
                    }
                }

                model ??= await _s1context.TrnExpenses
                    .Where(e => e.expense_isactive)
                    .Where(e => e.expense_year == year)
                    .Where(e => e.expense_month == month)
                    .Where(e => e.map_gl_dept_id == mapGlDeptId)
                    .OrderByDescending(e => e.expense_id)
                    .FirstOrDefaultAsync();

                var normalizedRemark = string.IsNullOrWhiteSpace(remark)
                    ? null
                    : remark.Trim();

                if (model == null && normalizedRemark == null)
                {
                    return (true, "Comment unchanged.");
                }

                var modifierName = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                var now = DateTimeHelper.NowUnspecified;

                if (model == null)
                {
                    var freezeAudit = await _s1context.TrnExpenses
                        .AsNoTracking()
                        .Where(e => e.expense_isactive)
                        .Where(e => e.expense_year == year)
                        .Where(e => e.expense_month == month)
                        .Where(e => e.expense_isfrozen)
                        .OrderByDescending(e => e.frozen_date)
                        .Select(e => new
                        {
                            e.frozen_by,
                            e.frozen_date
                        })
                        .FirstOrDefaultAsync();

                    model = new TrnExpenseModel
                    {
                        expense_year = year,
                        expense_month = month,
                        map_gl_dept_id = mapGlDeptId,
                        expense_plan = 0,
                        expense_actual = 0,
                        expense_actual_freeze = 0,
                        expense_remark = normalizedRemark,
                        expense_isfrozen = true,
                        frozen_by = freezeAudit?.frozen_by,
                        frozen_date = freezeAudit?.frozen_date,
                        expense_isactive = true,
                        created_by = modifierName,
                        created_date = now,
                        modified_by = modifierName,
                        modified_date = now
                    };

                    await _s1context.TrnExpenses.AddAsync(model);
                }
                else
                {
                    if (!model.expense_isfrozen)
                    {
                        return (false, "This expense is not frozen.");
                    }

                    model.expense_remark = normalizedRemark;
                    model.modified_by = modifierName;
                    model.modified_date = now;
                }

                await _s1context.SaveChangesAsync();

                return (true, "Comment saved.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public class SaveFrozenActualRequest
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public decimal Actual { get; set; }
    }

    public partial class BudgetControlService
    {
        public async Task<(bool success, string message)> SaveFrozenActualAsync(
            int expenseId,
            int mapGlDeptId,
            int year,
            int month,
            decimal actual,
            string employeeId)
        {
            try
            {
                if (year <= 0 || month < 1 || month > 12 || mapGlDeptId <= 0)
                {
                    return (false, "Invalid expense month or GL mapping.");
                }

                if (!await IsAccountingUserAsync(employeeId))
                {
                    return (false, "Accounting access required.");
                }

                if (!await IsExpenseMonthFrozenAsync(year, month))
                {
                    return (false, "Manual Actual adjustment is available after Monthly Freeze.");
                }

                var mappingExists = await _s1context.MasMapGlDept
                    .AsNoTracking()
                    .AnyAsync(x =>
                        x.map_gl_dept_id == mapGlDeptId &&
                        x.map_gl_dept_isactive);

                if (!mappingExists)
                {
                    return (false, "GL department mapping not found.");
                }

                TrnExpensesModel? model = null;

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

                if (model == null && actual == 0)
                {
                    return (true, "Actual unchanged.");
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

                    model = new TrnExpensesModel
                    {
                        expense_year = year,
                        expense_month = month,
                        map_gl_dept_id = mapGlDeptId,
                        expense_plan = 0,
                        expense_actual = actual,
                        expense_actual_freeze = actual,
                        expense_remark = null,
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

                    model.expense_actual = actual;
                    model.expense_actual_freeze = actual;
                    model.modified_by = modifierName;
                    model.modified_date = now;
                }

                await _s1context.SaveChangesAsync();

                return (true, "Frozen Actual updated successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

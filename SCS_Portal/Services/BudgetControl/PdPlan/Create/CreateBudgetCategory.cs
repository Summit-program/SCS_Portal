using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    public class CreateBudgetCategoryRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? EditDeptCode { get; set; }
    }

    public partial class PdPlanService
    {
        public async Task<(bool success, string message)>
            CreateBudgetCategoryAsync(
                string name,
                string? editDeptCode,
                string employeeId)
        {
            try
            {
                var categoryName = name?.Trim();

                if (string.IsNullOrWhiteSpace(categoryName))
                    return (false, "Category name is required.");

                var normalizedName = categoryName.ToUpper();

                var duplicateExists =
                    await _s1context.MasBudgetCategory.AnyAsync(
                        category =>
                            category.budget_category_name.ToUpper()
                            == normalizedName);

                if (duplicateExists)
                    return (false, "A category with this name already exists.");

                var currentMaximumOrder =
                    await _s1context.MasBudgetCategory
                        .MaxAsync(category =>
                            category.budget_category_displayorder)
                    ?? 0;

                var creatorName =
                    await _employeeLookup.GetEmployeeNameAsync(employeeId);

                var category = new MasBudgetCategoryModel
                {
                    budget_category_name = categoryName,
                    budget_category_displayorder =
                        currentMaximumOrder + 1,
                    budget_category_isactive = true,
                    budget_category_edit_dept_code = PdPlanDeptOwnership.NormalizeCode(editDeptCode),
                    created_by = creatorName,
                    created_date = DateTimeHelper.NowUnspecified,
                    modified_by = null,
                    modified_date = null
                };

                _s1context.MasBudgetCategory.Add(category);
                await _s1context.SaveChangesAsync();

                return (true, "Category created successfully.");
            }
            catch (Exception ex)
            {
                return (
                    false,
                    ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

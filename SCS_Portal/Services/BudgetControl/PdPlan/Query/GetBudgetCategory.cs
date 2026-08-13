using SCS_Portal.Services.BudgetControl.Shared;
﻿using Microsoft.EntityFrameworkCore;
using SCS_Portal.Helpers;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    public class BudgetItemManagementModel
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; }
        public List<string> EditDeptCodes { get; set; } = new();
        public int? AnchorR { get; set; }
        public List<BudgetItemRowConfig> Rows { get; set; } = new();
    }

    public class BudgetCategoryManagementModel
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; }
        public string? EditDeptCode { get; set; }
        public List<BudgetItemManagementModel> Items { get; set; } = new();
    }

    public partial class PdPlanService
    {
        public async Task<List<BudgetCategoryManagementModel>>
            GetBudgetCategoriesForManageAsync()
        {
            var allCategories = await _s1context.MasBudgetCategory
                .AsNoTracking()
                .OrderBy(c => c.budget_category_displayorder ?? int.MaxValue)
                .ThenBy(c => c.budget_category_id)
                .ToListAsync();

            var allItems = await _s1context.MasBudgetItem
                .AsNoTracking()
                .OrderBy(i => i.budget_category_id)
                .ThenBy(i => i.budget_item_displayorder ?? int.MaxValue)
                .ThenBy(i => i.budget_item_id)
                .ToListAsync();

            var rowConfigsByItemId = await GetPdPlanRowConfigsAsync(allItems);

            var itemEditDepartments = await _s1context.MasBudgetItemEditDept
                .AsNoTracking()
                .Where(m => m.budget_item_edit_dept_isactive)
                .ToListAsync();
            var editDepartmentsByItemId = itemEditDepartments
                .GroupBy(m => m.budget_item_id)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(m => DeptCodeHelper.Strip(m.budget_item_edit_dept_code))
                        .Where(code => code.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(code => code)
                        .ToList());

            // Reuse the sheet layout to find, for every item, the first row it anchors — the
            // editor uses this to tell apart items that intentionally share a display name
            // (e.g. several "Total" rows), without touching the name stored in the DB.
            var anchorRByItemId = new Dictionary<int, int>();
            foreach (var section in BuildSectionsFromDb(allCategories, allItems, rowConfigsByItemId, activeOnly: false))
            {
                foreach (var row in section.Rows)
                {
                    if (row.ParentItemId is int itemId && !anchorRByItemId.ContainsKey(itemId))
                        anchorRByItemId[itemId] = row.R;
                }
            }

            var itemsByCategory = allItems
                .GroupBy(i => i.budget_category_id)
                .ToDictionary(g => g.Key, g => g.ToList());

            return allCategories
                .Select(c => new BudgetCategoryManagementModel
                {
                    CategoryId = c.budget_category_id,
                    CategoryName = c.budget_category_name,
                    DisplayOrder = c.budget_category_displayorder ?? 0,
                    IsActive = c.budget_category_isactive,
                    EditDeptCode = c.budget_category_edit_dept_code,

                    Items = (itemsByCategory.TryGetValue(c.budget_category_id, out var categoryItems)
                            ? categoryItems
                            : new List<MasBudgetItemModel>())
                        .Select(i => new BudgetItemManagementModel
                        {
                            ItemId = i.budget_item_id,
                            ItemName = i.budget_item_name,
                            DisplayOrder = i.budget_item_displayorder ?? 0,
                            IsActive = i.budget_item_isactive,
                            EditDeptCodes = editDepartmentsByItemId.TryGetValue(i.budget_item_id, out var codes)
                                ? codes
                                : new List<string>(),
                            AnchorR = anchorRByItemId.TryGetValue(i.budget_item_id, out var r) ? r : (int?)null,
                            Rows = rowConfigsByItemId.TryGetValue(i.budget_item_id, out var normalizedRows)
                                ? normalizedRows
                                : new List<BudgetItemRowConfig>()
                        })
                        .ToList()
                })
                .ToList();
        }

        public async Task<List<DeptDto>> GetPdPlanEditDepartmentsAsync()
        {
            var rows = await _tigercontext.PNM_Dept
                .AsNoTracking()
                .Where(d => d.deptCode != null && d.deptCode != "")
                .Select(d => new { d.deptCode, d.deptName })
                .ToListAsync();

            return rows
                .Select(d => new DeptDto
                {
                    DeptCode = DeptCodeHelper.Strip(d.deptCode),
                    DeptName = d.deptName ?? d.deptCode!
                })
                .Where(d => d.DeptCode.Length > 0)
                .GroupBy(d => d.DeptCode, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(d => d.DeptCode)
                .ToList();
        }
    }
}

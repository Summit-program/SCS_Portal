using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl
{
    public class ExpensePlanTemplateExport
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public byte[]? Bytes { get; set; }
        public string FileName { get; set; } = string.Empty;
    }

    internal sealed class ExpensePlanTemplateExpense
    {
        public int ExpenseId { get; set; }
        public int MapGlDeptId { get; set; }
        public int Month { get; set; }
    }

    public partial class BudgetControlService
    {
        private static readonly string[] ExpensePlanTemplateMonthNames =
            { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        public async Task<ExpensePlanTemplateExport> ExportExpensePlanTemplateAsync(
            int year,
            string employeeId)
        {
            if (year <= 0)
                return new ExpensePlanTemplateExport { Message = "Invalid Budget Year." };
            try
            {
                var (loginDeptCode, loginDeptName, _) = await GetPersonDeptCodeAsync(employeeId);
                if (string.IsNullOrWhiteSpace(loginDeptCode))
                    return new ExpensePlanTemplateExport { Message = "Your department could not be identified." };

                var plan = await GetExpensesPlanAsync(new ExpensesPlanParams
                {
                    Year = year,
                    DeptCode = loginDeptCode,
                    DeptName = loginDeptName ?? string.Empty
                });

                var mapIds = plan.Rows.Select(x => x.MapGlDeptId).ToList();
                var expenses = mapIds.Count == 0
                    ? new List<ExpensePlanTemplateExpense>()
                    : await _s1context.TrnExpenses
                        .AsNoTracking()
                        .Where(x => x.expense_isactive && x.expense_year == year)
                        .Where(x => x.expense_month >= 1 && x.expense_month <= 12)
                        .Where(x => mapIds.Contains(x.map_gl_dept_id))
                        .Select(x => new ExpensePlanTemplateExpense
                        {
                            ExpenseId = x.expense_id,
                            MapGlDeptId = x.map_gl_dept_id,
                            Month = x.expense_month
                        })
                        .ToListAsync();

                var expenseByMapMonth = expenses
                    .GroupBy(x => (x.MapGlDeptId, x.Month))
                    .ToDictionary(x => x.Key, x => x.OrderByDescending(e => e.ExpenseId).First());
                var expenseIds = expenseByMapMonth.Values.Select(x => x.ExpenseId).ToList();
                var revisionByExpense = expenseIds.Count == 0
                    ? new Dictionary<int, (decimal Amount, string? Remark)>()
                    : (await _s1context.TrnExpenseVersion
                        .AsNoTracking()
                        .Where(x => expenseIds.Contains(x.expense_id))
                        .Where(x => x.expense_version_type == "Revision" && x.expense_version_iscurrent)
                        .Select(x => new
                        {
                            x.expense_id,
                            x.expense_version_id,
                            VersionNo = x.expense_version_no ?? 0,
                            Amount = x.expense_version_amount,
                            Remark = x.expense_version_remark
                        })
                        .ToListAsync())
                        .GroupBy(x => x.expense_id)
                        .ToDictionary(
                            x => x.Key,
                            x =>
                            {
                                var current = x.OrderByDescending(r => r.VersionNo)
                                    .ThenByDescending(r => r.expense_version_id)
                                    .First();
                                return (current.Amount, current.Remark);
                            });

                using var workbook = new XLWorkbook();
                var sheet = workbook.Worksheets.Add(GetDeptSheetName(loginDeptCode));
                BuildExpensePlanTemplateSheet(sheet, plan, expenseByMapMonth, revisionByExpense);

                using var stream = new MemoryStream();
                workbook.SaveAs(stream);
                return new ExpensePlanTemplateExport
                {
                    Success = true,
                    Bytes = stream.ToArray(),
                    FileName = $"Expense_Plan_{year}_{GetDeptSheetName(loginDeptCode)}.xlsx"
                };
            }
            catch (Exception ex)
            {
                return new ExpensePlanTemplateExport { Message = ex.InnerException?.Message ?? ex.Message };
            }
        }

        private static void BuildExpensePlanTemplateSheet(
            IXLWorksheet sheet,
            ExpensesPlanResponse plan,
            IReadOnlyDictionary<(int MapGlDeptId, int Month), ExpensePlanTemplateExpense> expenseByMapMonth,
            IReadOnlyDictionary<int, (decimal Amount, string? Remark)> revisionByExpense)
        {
            const int firstPlanColumn = 5; // E: A=code, B=English, C=Thai, D=spacer
            const int lastColumn = 39; // AM
            const int headerRow = 4;
            const int firstDataRow = 5;

            sheet.ShowGridLines = false;
            sheet.Range(1, 1, 1, lastColumn).Merge();
            sheet.Cell(1, 1).Value = $"Expense Plan Input — {plan.DeptCode} ({plan.Year})";
            sheet.Cell(1, 1).Style.Font.Bold = true;
            sheet.Cell(1, 1).Style.Font.FontSize = 16;

            sheet.Range(2, 1, 2, lastColumn).Merge();
            sheet.Cell(2, 1).Value = "Enter Plan and Revision amounts. Optional Excel Notes are used as comments; otherwise edit comments in the import preview.";
            sheet.Cell(2, 1).Style.Font.Italic = true;
            sheet.Cell(2, 1).Style.Alignment.WrapText = true;
            sheet.Row(2).Height = 30;

            sheet.Cell(headerRow, 1).Value = "Account Code";
            sheet.Cell(headerRow, 2).Value = "Account Name (EN)";
            sheet.Cell(headerRow, 3).Value = "Account Name (TH)";
            for (var month = 0; month < 12; month++)
            {
                var planColumn = firstPlanColumn + (month * 3);
                sheet.Cell(headerRow, planColumn).Value = $"{ExpensePlanTemplateMonthNames[month]} Plan";
                sheet.Cell(headerRow, planColumn + 1).Value = $"{ExpensePlanTemplateMonthNames[month]} Revision";
            }

            var currentRow = firstDataRow;
            foreach (var row in plan.Rows.OrderBy(x => x.AccountCode, StringComparer.OrdinalIgnoreCase))
            {
                sheet.Cell(currentRow, 1).SetValue(row.AccountCode);
                sheet.Cell(currentRow, 2).SetValue(row.AccountDescription);
                sheet.Cell(currentRow, 3).SetValue(row.AccountDescriptionTh);

                for (var month = 1; month <= 12; month++)
                {
                    var planColumn = firstPlanColumn + ((month - 1) * 3);
                    var planCell = sheet.Cell(currentRow, planColumn);
                    var revisionCell = sheet.Cell(currentRow, planColumn + 1);
                    var planAmount = GetExpensePlanMonthAmount(row, month);

                    planCell.Value = planAmount;

                    var revisionAmount = planAmount;
                    if (expenseByMapMonth.TryGetValue((row.MapGlDeptId, month), out var expense) &&
                        revisionByExpense.TryGetValue(expense.ExpenseId, out var revision))
                    {
                        revisionAmount = revision.Amount;
                    }
                    revisionCell.Value = revisionAmount;
                }

                currentRow++;
            }

            var lastDataRow = Math.Max(firstDataRow, currentRow - 1);
            var usedRange = sheet.Range(headerRow, 1, lastDataRow, lastColumn);
            usedRange.Style.Border.OutsideBorder = XLBorderStyleValues.None;
            usedRange.Style.Border.InsideBorder = XLBorderStyleValues.None;

            // Keep the Account section and each month as separate bordered blocks.
            // The columns between months are intentional blank space, not table cells.
            var accountRange = sheet.Range(headerRow, 1, lastDataRow, 3);
            accountRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            accountRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            for (var month = 1; month <= 12; month++)
            {
                var planColumn = firstPlanColumn + ((month - 1) * 3);
                var monthRange = sheet.Range(headerRow, planColumn, lastDataRow, planColumn + 1);
                monthRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                monthRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            }

            sheet.Range(headerRow, 1, headerRow, lastColumn).Style.Font.Bold = true;
            sheet.Range(headerRow, 1, headerRow, lastColumn).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            sheet.Range(headerRow, 1, headerRow, lastColumn).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.Row(headerRow).Height = 30;

            sheet.Column(1).Width = 14;
            sheet.Column(2).Width = 27;
            sheet.Column(3).Width = 27;
            for (var column = 4; column <= lastColumn; column++) sheet.Column(column).Width = 14;
            for (var column = 4; column <= 37; column += 3)
            {
                sheet.Column(column).Width = 3;
                var spacerRange = sheet.Range(headerRow, column, lastDataRow, column);
                spacerRange.Style.Border.LeftBorder = XLBorderStyleValues.None;
                spacerRange.Style.Border.RightBorder = XLBorderStyleValues.None;
                spacerRange.Style.Border.TopBorder = XLBorderStyleValues.None;
                spacerRange.Style.Border.BottomBorder = XLBorderStyleValues.None;
            }

            sheet.Range(firstDataRow, firstPlanColumn, lastDataRow, lastColumn).Style.NumberFormat.Format = "#,##0.00;(#,##0.00);-";
            sheet.SheetView.FreezeRows(headerRow);
            sheet.SheetView.FreezeColumns(3);
        }

        private static decimal GetExpensePlanMonthAmount(ExpensesPlanRow row, int month) => month switch
        {
            1 => row.Month1, 2 => row.Month2, 3 => row.Month3, 4 => row.Month4,
            5 => row.Month5, 6 => row.Month6, 7 => row.Month7, 8 => row.Month8,
            9 => row.Month9, 10 => row.Month10, 11 => row.Month11, 12 => row.Month12,
            _ => 0m
        };

    }
}

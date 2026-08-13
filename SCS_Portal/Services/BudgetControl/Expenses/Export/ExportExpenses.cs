using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public class ExpensesExportParams
    {
        public int Year { get; set; }
        public string? DeptCode { get; set; }
    }

    public partial class ExpensesService
    {
        private const int ExportFirstDataRow = 6;
        private const int ExportTotalStartColumn = 5;
        private const int ExportFirstMonthColumn = 15;
        private const int ExportAnnualComparisonStartColumn = 135;
        private const int ExportLastColumn = 144;

        private static readonly string[] ExpenseExportMetricHeaders =
        {
            "Budget", "Budget Rev.", "Bgt vs Rev", "%", "Actual",
            "Bgt vs Act", "%", "Bgt rev. vs Act", "%"
        };

        public async Task<(byte[] bytes, string fileName)> ExportExpensesAsync(ExpensesExportParams p)
        {
            if (p.Year is < 2000 or > 2100)
                throw new ArgumentOutOfRangeException(nameof(p.Year), "Invalid Budget Year.");

            var deptCode = p.DeptCode?.Trim();
            if (string.IsNullOrWhiteSpace(deptCode))
                throw new ArgumentException("Department is required.", nameof(p.DeptCode));

            var mappings = await _s1context.MasMapGlDept
                .AsNoTracking()
                .Where(x => x.map_gl_dept_isactive && x.dept_cmb2code == deptCode)
                .OrderBy(x => x.account_code)
                .Select(x => new ExpenseExportMapping
                {
                    MapGlDeptId = x.map_gl_dept_id,
                    AccountCode = x.account_code ?? string.Empty,
                    Description = x.account_code ?? string.Empty
                })
                .ToListAsync();

            if (mappings.Count == 0)
                throw new InvalidOperationException("No active GL mappings were found for this department.");

            var mapIds = mappings.Select(x => x.MapGlDeptId).ToList();
            var expenseRows = await _s1context.TrnExpenses
                .AsNoTracking()
                .Where(x => x.expense_isactive)
                .Where(x => mapIds.Contains(x.map_gl_dept_id))
                .Where(x => x.expense_year == p.Year || x.expense_year == p.Year - 1)
                .Select(x => new ExpenseExportSourceRow
                {
                    ExpenseId = x.expense_id,
                    Year = x.expense_year,
                    Month = x.expense_month,
                    MapGlDeptId = x.map_gl_dept_id,
                    Budget = x.expense_plan,
                    Actual = x.expense_actual,
                    ActualComment = x.expense_remark
                })
                .ToListAsync();

            var currentGroups = expenseRows
                .Where(x => x.Year == p.Year && x.Month is >= 1 and <= 12)
                .GroupBy(x => (x.MapGlDeptId, x.Month))
                .ToList();

            var latestExpenseIds = currentGroups
                .Select(g => g.OrderByDescending(x => x.ExpenseId).First().ExpenseId)
                .Distinct()
                .ToList();

            var currentVersions = latestExpenseIds.Count == 0
                ? new List<ExpenseExportVersionValue>()
                : await _s1context.TrnExpenseVersion
                    .AsNoTracking()
                    .Where(x => latestExpenseIds.Contains(x.expense_id))
                    .Where(x => x.expense_version_type == "Original" || x.expense_version_type == "Revision")
                    .Select(x => new ExpenseExportVersionValue
                    {
                        ExpenseId = x.expense_id,
                        VersionType = x.expense_version_type ?? string.Empty,
                        VersionNo = x.expense_version_no ?? 0,
                        VersionId = x.expense_version_id,
                        Amount = x.expense_version_amount,
                        Remark = x.expense_version_remark,
                        IsCurrent = x.expense_version_iscurrent
                    })
                    .ToListAsync();

            var originalVersions = currentVersions
                .Where(x => x.VersionType == "Original")
                .GroupBy(x => x.ExpenseId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.VersionNo)
                        .ThenByDescending(x => x.VersionId)
                        .First());

            var currentRevisions = currentVersions
                .Where(x => x.VersionType == "Revision" && x.IsCurrent)
                .GroupBy(x => x.ExpenseId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.VersionNo)
                        .ThenByDescending(x => x.VersionId)
                        .First());

            var monthValues = currentGroups.ToDictionary(
                g => g.Key,
                g =>
                {
                    var latestExpense = g.OrderByDescending(x => x.ExpenseId).First();
                    var latestExpenseId = latestExpense.ExpenseId;
                    var budget = g.Sum(x => x.Budget);
                    originalVersions.TryGetValue(latestExpenseId, out var originalVersion);
                    currentRevisions.TryGetValue(latestExpenseId, out var revisionVersion);
                    return new ExpenseExportMonthValue
                    {
                        Budget = budget,
                        BudgetRevision = revisionVersion?.Amount ?? budget,
                        Actual = g.Sum(x => x.Actual),
                        BudgetComment = originalVersion?.Remark,
                        RevisionComment = revisionVersion?.Remark,
                        ActualComment = latestExpense.ActualComment
                    };
                });

            var priorYearActualByMapId = expenseRows
                .Where(x => x.Year == p.Year - 1 && x.Month is >= 1 and <= 12)
                .GroupBy(x => x.MapGlDeptId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Actual));

            var accountCodes = mappings
                .Select(x => x.AccountCode)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            Dictionary<string, (string? name, string? nameTh)> accountNames;
            try
            {
                accountNames = await _glAccountService.GetAccountNamesAsync(accountCodes);
            }
            catch
            {
                accountNames = new Dictionary<string, (string? name, string? nameTh)>(StringComparer.OrdinalIgnoreCase);
            }

            foreach (var mapping in mappings)
            {
                if (!accountNames.TryGetValue(mapping.AccountCode, out var account))
                    continue;

                mapping.Description = account.name ?? mapping.AccountCode;
                mapping.DescriptionTh = account.nameTh ?? string.Empty;
            }

            using var workbook = BuildExpenseExportWorkbook(p.Year, deptCode, mappings, monthValues, priorYearActualByMapId);
            workbook.RecalculateAllFormulas();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);

            var shortDeptName = GetExpenseExportDepartmentName(deptCode);
            var now = DateTimeHelper.NowUnspecified;
            return (stream.ToArray(), $"Budget_Expense_{shortDeptName}_{p.Year}_{now:yyyyMMdd_HHmm}.xlsx");
        }

        private static XLWorkbook BuildExpenseExportWorkbook(
            int year,
            string deptCode,
            IReadOnlyList<ExpenseExportMapping> mappings,
            IReadOnlyDictionary<(int MapGlDeptId, int Month), ExpenseExportMonthValue> monthValues,
            IReadOnlyDictionary<int, decimal> priorYearActualByMapId)
        {
            var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add(GetExpenseExportDepartmentName(deptCode));
            var totalRow = ExportFirstDataRow + mappings.Count;
            ConfigureExpenseExportSheet(worksheet, year, deptCode, totalRow);

            for (var index = 0; index < mappings.Count; index++)
            {
                var row = ExportFirstDataRow + index;
                var mapping = mappings[index];
                worksheet.Cell(row, 1).SetValue(mapping.AccountCode);
                worksheet.Cell(row, 1).Style.NumberFormat.Format = "@";
                worksheet.Cell(row, 2).SetValue(mapping.Description);
                worksheet.Cell(row, 3).SetValue(mapping.DescriptionTh);

                for (var month = 1; month <= 12; month++)
                {
                    monthValues.TryGetValue((mapping.MapGlDeptId, month), out var value);
                    WriteExpenseExportMetricRow(
                        worksheet,
                        row,
                        ExportFirstMonthColumn + ((month - 1) * 10),
                        value?.Budget ?? 0,
                        value?.BudgetRevision ?? 0,
                        value?.Actual ?? 0,
                        value?.BudgetComment,
                        value?.RevisionComment,
                        value?.ActualComment);
                }

                WriteExpenseExportAnnualTotalFormulas(worksheet, row);
                WriteExpenseExportComparisonFormulas(
                    worksheet,
                    row,
                    priorYearActualByMapId.TryGetValue(mapping.MapGlDeptId, out var priorActual) ? priorActual : 0);
            }

            WriteExpenseExportTotalRow(worksheet, totalRow);
            ApplyExpenseExportBodyStyle(worksheet, totalRow);
            return workbook;
        }

        private static void ConfigureExpenseExportSheet(IXLWorksheet worksheet, int year, string deptCode, int totalRow)
        {
            worksheet.ShowGridLines = false;
            worksheet.SheetView.FreezeRows(5);
            worksheet.SheetView.FreezeColumns(3);
            worksheet.SheetView.ZoomScale = 60;
            worksheet.Cell(1, 1).SetValue("SUMMIT CHUGOKU SEIRA CO., LTD.");
            worksheet.Cell(1, 1).Style.Font.Bold = true;
            worksheet.Cell(1, 1).Style.Font.FontSize = 12;
            worksheet.Cell(2, 1).SetValue($"Compare Budget and Actual Expenses of {year}");
            worksheet.Cell(2, 1).Style.Font.Bold = true;
            worksheet.Cell(3, 1).SetValue($"Department: {GetExpenseExportDepartmentName(deptCode)}");
            worksheet.Cell(3, 13).SetValue("Unit : Baht");
            worksheet.Cell(3, 13).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

            MergeExpenseExportHeader(worksheet, "A4:A5", "Account Code");
            MergeExpenseExportHeader(worksheet, "B4:B5", "Description");
            MergeExpenseExportHeader(worksheet, "C4:C5", "รายการ");
            ConfigureExpenseExportMetricHeader(worksheet, ExportTotalStartColumn, "Total", XLColor.FromHtml("#D9E1F2"));

            var monthNames = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
            for (var month = 0; month < monthNames.Length; month++)
            {
                ConfigureExpenseExportMetricHeader(
                    worksheet,
                    ExportFirstMonthColumn + (month * 10),
                    monthNames[month],
                    month % 2 == 0 ? XLColor.FromHtml("#EAF2F8") : XLColor.FromHtml("#F7F9F9"));
            }

            var comparisonHeaders = new[]
            {
                ($"Y {year}", "Annual Budget", "#EADCF8"),
                ($"Y {year}", "Annual Budget Rev.", "#EADCF8"),
                ($"Y {year}", "Annual Actual", "#EADCF8"),
                ("Diff", "Bgt vs Act", "#F4CCCC"),
                ("", "%", "#F4CCCC"),
                ($"Y {year - 1}", "Prior Year Actual", "#D9EAD3"),
                ("Diff", "Act vs PY", "#D9EAD3"),
                ("", "%", "#D9EAD3"),
                ($"Y {year}", "Budget Before rev.", "#FCE5CD"),
                ($"Y {year}", "Budget Target saving 10%", "#FCE5CD")
            };

            for (var index = 0; index < comparisonHeaders.Length; index++)
            {
                var column = ExportAnnualComparisonStartColumn + index;
                worksheet.Cell(4, column).SetValue(comparisonHeaders[index].Item1);
                worksheet.Cell(5, column).SetValue(comparisonHeaders[index].Item2);
                worksheet.Range(4, column, 5, column).Style.Fill.BackgroundColor = XLColor.FromHtml(comparisonHeaders[index].Item3);
            }

            var comparisonHeader = worksheet.Range(4, ExportAnnualComparisonStartColumn, 5, ExportLastColumn);
            comparisonHeader.Style.Font.Bold = true;
            comparisonHeader.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            comparisonHeader.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            comparisonHeader.Style.Alignment.WrapText = true;
            ApplyExpenseExportBorders(comparisonHeader);

            worksheet.Row(4).Height = 22;
            worksheet.Row(5).Height = 42;
            worksheet.Column(1).Width = 14;
            worksheet.Column(2).Width = 34;
            worksheet.Column(3).Width = 30;
            worksheet.Column(4).Width = 2;
            ConfigureExpenseExportMetricWidths(worksheet, ExportTotalStartColumn);
            worksheet.Column(14).Width = 2;

            for (var month = 0; month < 12; month++)
            {
                var startColumn = ExportFirstMonthColumn + (month * 10);
                ConfigureExpenseExportMetricWidths(worksheet, startColumn);
                worksheet.Column(startColumn + 9).Width = 2;
            }

            for (var column = ExportAnnualComparisonStartColumn; column <= ExportLastColumn; column++)
                worksheet.Column(column).Width = column is 139 or 142 ? 8 : 15;

            worksheet.Range(1, 1, totalRow, ExportLastColumn).Style.Font.FontName = "Aptos Narrow";
            worksheet.Range(4, 1, 5, ExportLastColumn).Style.Font.FontSize = 10;
            worksheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            worksheet.PageSetup.FitToPages(1, 0);
            worksheet.PageSetup.SetRowsToRepeatAtTop(1, 5);
            worksheet.PageSetup.PrintAreas.Add(1, 1, totalRow, ExportLastColumn);
        }

        private static void MergeExpenseExportHeader(IXLWorksheet worksheet, string rangeAddress, string value)
        {
            var range = worksheet.Range(rangeAddress);
            range.Merge();
            range.FirstCell().SetValue(value);
            range.Style.Font.Bold = true;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            range.Style.Alignment.WrapText = true;
            range.Style.Fill.BackgroundColor = XLColor.FromHtml("#F2F2F2");
            ApplyExpenseExportBorders(range);
        }

        private static void ConfigureExpenseExportMetricHeader(IXLWorksheet worksheet, int startColumn, string groupName, XLColor fillColor)
        {
            var groupHeader = worksheet.Range(4, startColumn, 4, startColumn + 8);
            groupHeader.Merge();
            groupHeader.FirstCell().SetValue(groupName);
            for (var index = 0; index < ExpenseExportMetricHeaders.Length; index++)
                worksheet.Cell(5, startColumn + index).SetValue(ExpenseExportMetricHeaders[index]);

            var header = worksheet.Range(4, startColumn, 5, startColumn + 8);
            header.Style.Fill.BackgroundColor = fillColor;
            header.Style.Font.Bold = true;
            header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            header.Style.Alignment.WrapText = true;
            ApplyExpenseExportBorders(header);
        }

        private static void ConfigureExpenseExportMetricWidths(IXLWorksheet worksheet, int startColumn)
        {
            for (var offset = 0; offset < 9; offset++)
                worksheet.Column(startColumn + offset).Width = offset is 3 or 6 or 8 ? 8 : 13;
        }

        private static void WriteExpenseExportMetricRow(
            IXLWorksheet worksheet,
            int row,
            int startColumn,
            decimal budget,
            decimal budgetRevision,
            decimal actual,
            string? budgetComment,
            string? revisionComment,
            string? actualComment)
        {
            worksheet.Cell(row, startColumn).SetValue(budget);
            worksheet.Cell(row, startColumn + 1).SetValue(budgetRevision);
            worksheet.Cell(row, startColumn + 2).FormulaA1 = $"{GetExpenseExportCell(row, startColumn)}-{GetExpenseExportCell(row, startColumn + 1)}";
            worksheet.Cell(row, startColumn + 3).FormulaA1 = $"IFERROR({GetExpenseExportCell(row, startColumn + 2)}/{GetExpenseExportCell(row, startColumn)},0)";
            worksheet.Cell(row, startColumn + 4).SetValue(actual);
            worksheet.Cell(row, startColumn + 5).FormulaA1 = $"{GetExpenseExportCell(row, startColumn)}-{GetExpenseExportCell(row, startColumn + 4)}";
            worksheet.Cell(row, startColumn + 6).FormulaA1 = $"IFERROR({GetExpenseExportCell(row, startColumn + 5)}/{GetExpenseExportCell(row, startColumn)},0)";
            worksheet.Cell(row, startColumn + 7).FormulaA1 = $"{GetExpenseExportCell(row, startColumn + 1)}-{GetExpenseExportCell(row, startColumn + 4)}";
            worksheet.Cell(row, startColumn + 8).FormulaA1 = $"IFERROR({GetExpenseExportCell(row, startColumn + 7)}/{GetExpenseExportCell(row, startColumn + 1)},0)";

            AddExpenseExportNote(worksheet.Cell(row, startColumn), budgetComment);
            AddExpenseExportNote(worksheet.Cell(row, startColumn + 1), revisionComment);
            AddExpenseExportNote(worksheet.Cell(row, startColumn + 4), actualComment);
        }

        private static void AddExpenseExportNote(IXLCell cell, string? comment)
        {
            if (string.IsNullOrWhiteSpace(comment))
                return;

            var note = cell.CreateComment();
            note.AddText(comment.Trim());
            note.SetAuthor("SCS Portal");
        }

        private static void WriteExpenseExportAnnualTotalFormulas(IXLWorksheet worksheet, int row)
        {
            var budgetCells = new List<string>();
            var revisionCells = new List<string>();
            var actualCells = new List<string>();
            for (var month = 0; month < 12; month++)
            {
                var startColumn = ExportFirstMonthColumn + (month * 10);
                budgetCells.Add(GetExpenseExportCell(row, startColumn));
                revisionCells.Add(GetExpenseExportCell(row, startColumn + 1));
                actualCells.Add(GetExpenseExportCell(row, startColumn + 4));
            }

            worksheet.Cell(row, 5).FormulaA1 = $"SUM({string.Join(',', budgetCells)})";
            worksheet.Cell(row, 6).FormulaA1 = $"SUM({string.Join(',', revisionCells)})";
            worksheet.Cell(row, 7).FormulaA1 = $"E{row}-F{row}";
            worksheet.Cell(row, 8).FormulaA1 = $"IFERROR(G{row}/E{row},0)";
            worksheet.Cell(row, 9).FormulaA1 = $"SUM({string.Join(',', actualCells)})";
            worksheet.Cell(row, 10).FormulaA1 = $"E{row}-I{row}";
            worksheet.Cell(row, 11).FormulaA1 = $"IFERROR(J{row}/E{row},0)";
            worksheet.Cell(row, 12).FormulaA1 = $"F{row}-I{row}";
            worksheet.Cell(row, 13).FormulaA1 = $"IFERROR(L{row}/F{row},0)";
        }

        private static void WriteExpenseExportComparisonFormulas(IXLWorksheet worksheet, int row, decimal priorYearActual)
        {
            worksheet.Cell(row, 135).FormulaA1 = $"E{row}";
            worksheet.Cell(row, 136).FormulaA1 = $"F{row}";
            worksheet.Cell(row, 137).FormulaA1 = $"I{row}";
            worksheet.Cell(row, 138).FormulaA1 = $"E{row}-I{row}";
            worksheet.Cell(row, 139).FormulaA1 = $"IFERROR(EH{row}/EE{row},0)";
            worksheet.Cell(row, 140).SetValue(priorYearActual);
            worksheet.Cell(row, 141).FormulaA1 = $"EG{row}-EJ{row}";
            worksheet.Cell(row, 142).FormulaA1 = $"IFERROR(EK{row}/EJ{row},0)";
            worksheet.Cell(row, 143).FormulaA1 = $"E{row}";
            worksheet.Cell(row, 144).FormulaA1 = $"EM{row}*90%";
        }

        private static void WriteExpenseExportTotalRow(IXLWorksheet worksheet, int totalRow)
        {
            worksheet.Range(totalRow, 1, totalRow, 3).Merge();
            worksheet.Cell(totalRow, 1).SetValue("Total");
            worksheet.Cell(totalRow, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            for (var month = 0; month < 12; month++)
                WriteExpenseExportTotalMetricFormulas(worksheet, totalRow, ExportFirstMonthColumn + (month * 10));

            WriteExpenseExportTotalMetricFormulas(worksheet, totalRow, ExportTotalStartColumn);
            worksheet.Cell(totalRow, 135).FormulaA1 = $"E{totalRow}";
            worksheet.Cell(totalRow, 136).FormulaA1 = $"F{totalRow}";
            worksheet.Cell(totalRow, 137).FormulaA1 = $"I{totalRow}";
            worksheet.Cell(totalRow, 138).FormulaA1 = $"E{totalRow}-I{totalRow}";
            worksheet.Cell(totalRow, 139).FormulaA1 = $"IFERROR(EH{totalRow}/EE{totalRow},0)";
            worksheet.Cell(totalRow, 140).FormulaA1 = $"SUM(EJ{ExportFirstDataRow}:EJ{totalRow - 1})";
            worksheet.Cell(totalRow, 141).FormulaA1 = $"EG{totalRow}-EJ{totalRow}";
            worksheet.Cell(totalRow, 142).FormulaA1 = $"IFERROR(EK{totalRow}/EJ{totalRow},0)";
            worksheet.Cell(totalRow, 143).FormulaA1 = $"E{totalRow}";
            worksheet.Cell(totalRow, 144).FormulaA1 = $"EM{totalRow}*90%";
        }

        private static void WriteExpenseExportTotalMetricFormulas(IXLWorksheet worksheet, int row, int startColumn)
        {
            var lastDataRow = row - 1;
            var budgetColumn = GetExpenseExportColumnName(startColumn);
            var revisionColumn = GetExpenseExportColumnName(startColumn + 1);
            var actualColumn = GetExpenseExportColumnName(startColumn + 4);
            worksheet.Cell(row, startColumn).FormulaA1 = $"SUM({budgetColumn}{ExportFirstDataRow}:{budgetColumn}{lastDataRow})";
            worksheet.Cell(row, startColumn + 1).FormulaA1 = $"SUM({revisionColumn}{ExportFirstDataRow}:{revisionColumn}{lastDataRow})";
            worksheet.Cell(row, startColumn + 2).FormulaA1 = $"{GetExpenseExportCell(row, startColumn)}-{GetExpenseExportCell(row, startColumn + 1)}";
            worksheet.Cell(row, startColumn + 3).FormulaA1 = $"IFERROR({GetExpenseExportCell(row, startColumn + 2)}/{GetExpenseExportCell(row, startColumn)},0)";
            worksheet.Cell(row, startColumn + 4).FormulaA1 = $"SUM({actualColumn}{ExportFirstDataRow}:{actualColumn}{lastDataRow})";
            worksheet.Cell(row, startColumn + 5).FormulaA1 = $"{GetExpenseExportCell(row, startColumn)}-{GetExpenseExportCell(row, startColumn + 4)}";
            worksheet.Cell(row, startColumn + 6).FormulaA1 = $"IFERROR({GetExpenseExportCell(row, startColumn + 5)}/{GetExpenseExportCell(row, startColumn)},0)";
            worksheet.Cell(row, startColumn + 7).FormulaA1 = $"{GetExpenseExportCell(row, startColumn + 1)}-{GetExpenseExportCell(row, startColumn + 4)}";
            worksheet.Cell(row, startColumn + 8).FormulaA1 = $"IFERROR({GetExpenseExportCell(row, startColumn + 7)}/{GetExpenseExportCell(row, startColumn + 1)},0)";
        }

        private static void ApplyExpenseExportBodyStyle(IXLWorksheet worksheet, int totalRow)
        {
            const string amountFormat = "#,##0.00;[Red](#,##0.00);-";
            const string percentFormat = "0.0%;[Red](0.0%);-";
            ApplyExpenseExportMetricBodyStyle(worksheet, ExportTotalStartColumn, totalRow, amountFormat, percentFormat);
            for (var month = 0; month < 12; month++)
                ApplyExpenseExportMetricBodyStyle(worksheet, ExportFirstMonthColumn + (month * 10), totalRow, amountFormat, percentFormat);

            var comparisonBody = worksheet.Range(ExportFirstDataRow, ExportAnnualComparisonStartColumn, totalRow, ExportLastColumn);
            comparisonBody.Style.NumberFormat.Format = amountFormat;
            worksheet.Range(ExportFirstDataRow, 139, totalRow, 139).Style.NumberFormat.Format = percentFormat;
            worksheet.Range(ExportFirstDataRow, 142, totalRow, 142).Style.NumberFormat.Format = percentFormat;
            ApplyExpenseExportBorders(comparisonBody);

            var labelBody = worksheet.Range(ExportFirstDataRow, 1, totalRow, 3);
            labelBody.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            labelBody.Style.Border.BottomBorder = XLBorderStyleValues.Hair;
            labelBody.Style.Border.BottomBorderColor = XLColor.FromHtml("#B7B7B7");
            worksheet.Range(ExportFirstDataRow, 2, totalRow - 1, 3).Style.Alignment.WrapText = true;
            worksheet.Range(totalRow, 1, totalRow, ExportLastColumn).Style.Font.Bold = true;
            worksheet.Range(totalRow, 1, totalRow, ExportLastColumn).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF2CC");
            worksheet.Row(totalRow).Height = 22;
        }

        private static void ApplyExpenseExportMetricBodyStyle(IXLWorksheet worksheet, int startColumn, int totalRow, string amountFormat, string percentFormat)
        {
            var range = worksheet.Range(ExportFirstDataRow, startColumn, totalRow, startColumn + 8);
            range.Style.NumberFormat.Format = amountFormat;
            worksheet.Range(ExportFirstDataRow, startColumn + 3, totalRow, startColumn + 3).Style.NumberFormat.Format = percentFormat;
            worksheet.Range(ExportFirstDataRow, startColumn + 6, totalRow, startColumn + 6).Style.NumberFormat.Format = percentFormat;
            worksheet.Range(ExportFirstDataRow, startColumn + 8, totalRow, startColumn + 8).Style.NumberFormat.Format = percentFormat;
            ApplyExpenseExportBorders(range);
        }

        private static void ApplyExpenseExportBorders(IXLRange range)
        {
            range.Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
            range.Style.Border.InsideBorder = XLBorderStyleValues.Hair;
            range.Style.Border.OutsideBorderColor = XLColor.Black;
            range.Style.Border.InsideBorderColor = XLColor.FromHtml("#A6A6A6");
        }

        private static string GetExpenseExportCell(int row, int column) => $"{GetExpenseExportColumnName(column)}{row}";

        private static string GetExpenseExportColumnName(int column)
        {
            var result = string.Empty;
            while (column > 0)
            {
                column--;
                result = (char)('A' + (column % 26)) + result;
                column /= 26;
            }
            return result;
        }

        private static string GetExpenseExportDepartmentName(string deptCode)
        {
            var trimmed = deptCode.Trim();
            var index = 0;
            while (index < trimmed.Length && char.IsDigit(trimmed[index]))
                index++;

            var name = trimmed[index..].TrimStart(' ', '-', '_');
            if (string.IsNullOrWhiteSpace(name))
                name = trimmed;

            foreach (var invalidCharacter in new[] { ':', '\\', '/', '?', '*', '[', ']' })
                name = name.Replace(invalidCharacter.ToString(), string.Empty);

            return string.IsNullOrWhiteSpace(name) ? "Expenses" : name[..Math.Min(name.Length, 31)];
        }

        private sealed class ExpenseExportMapping
        {
            public int MapGlDeptId { get; set; }
            public string AccountCode { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;
            public string DescriptionTh { get; set; } = string.Empty;
        }

        private sealed class ExpenseExportSourceRow
        {
            public int ExpenseId { get; set; }
            public int Year { get; set; }
            public int Month { get; set; }
            public int MapGlDeptId { get; set; }
            public decimal Budget { get; set; }
            public decimal Actual { get; set; }
            public string? ActualComment { get; set; }
        }

        private sealed class ExpenseExportVersionValue
        {
            public int ExpenseId { get; set; }
            public string VersionType { get; set; } = string.Empty;
            public int VersionNo { get; set; }
            public int VersionId { get; set; }
            public decimal Amount { get; set; }
            public string? Remark { get; set; }
            public bool IsCurrent { get; set; }
        }

        private sealed class ExpenseExportMonthValue
        {
            public decimal Budget { get; set; }
            public decimal BudgetRevision { get; set; }
            public decimal Actual { get; set; }
            public string? BudgetComment { get; set; }
            public string? RevisionComment { get; set; }
            public string? ActualComment { get; set; }
        }
    }
}

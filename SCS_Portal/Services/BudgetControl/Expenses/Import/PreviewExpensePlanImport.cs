using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public class ExpensePlanImportPreview
    {
        public int Year { get; set; }
        public string DeptCode { get; set; } = string.Empty;
        public string SheetName { get; set; } = string.Empty;
        public int UpdatedCount { get; set; }
        public int UnchangedCount { get; set; }
        public int ResetToZeroCount { get; set; }
        public int IgnoredGlCount { get; set; }
        public List<int> SelectedMonths { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public List<ExpensePlanImportPreviewRow> Rows { get; set; } = new();
    }

    public class ExpensePlanImportPreviewRow
    {
        public string AccountCode { get; set; } = string.Empty;
        public int Month { get; set; }
        public decimal CurrentBudget { get; set; }
        public decimal ImportedBudget { get; set; }
        public decimal CurrentBudgetRev { get; set; }
        public decimal ImportedBudgetRev { get; set; }
        public string? CurrentBudgetRemark { get; set; }
        public string? ImportedBudgetRemark { get; set; }
        public string? CurrentBudgetRevRemark { get; set; }
        public string? ImportedBudgetRevRemark { get; set; }
        public bool IsMissingFromWorkbook { get; set; }
        public bool BudgetChanged { get; set; }
        public bool BudgetRevChanged { get; set; }
        public bool BudgetRemarkChanged { get; set; }
        public bool BudgetRevRemarkChanged { get; set; }
        public bool IsBudgetCommentRequired { get; set; }
        public bool IsBudgetRevCommentRequired { get; set; }
    }

    public partial class ExpensesService
    {
        private static readonly (string Label, int BudgetColumn, int BudgetRevColumn)[] LegacyExpensePlanTemplateMonths =
        {
            ("Jan", 15, 16), ("Feb", 25, 26), ("Mar", 35, 36), ("Apr", 45, 46),
            ("May", 55, 56), ("Jun", 65, 66), ("Jul", 75, 76), ("Aug", 85, 86),
            ("Sep", 95, 96), ("Oct", 105, 106), ("Nov", 115, 116), ("Dec", 125, 126)
        };

        /// <summary>
        /// Reads the department's established Budget Expense workbook and reports exactly which
        /// Budget, Budget Rev., and cell-note remarks differ from the portal. This operation never
        /// writes to the database; the later confirm operation will consume this validated contract.
        /// </summary>
        public async Task<(bool success, ExpensePlanImportPreview? preview, string message)>
            PreviewExpensePlanImportAsync(IFormFile file, int year, string employeeId, List<int>? months)
        {
            if (file == null || file.Length == 0)
                return (false, null, "No Excel file was uploaded.");
            if (year <= 0)
                return (false, null, "Invalid Budget Year.");

            var (loginDeptCode, _, _) = await _scope.GetPersonDeptCodeAsync(employeeId);
            if (string.IsNullOrWhiteSpace(loginDeptCode))
                return (false, null, "Your department could not be identified.");
            var (monthsValid, selectedMonths, monthsMessage) = NormalizeExpensePlanImportMonths(months);
            if (!monthsValid)
                return (false, null, monthsMessage);
            if (await IsExpensePlanFrozenAsync(year))
                return (false, null, "The Annual Plan is frozen for this Budget Year. Please use Revision.");

            var extension = Path.GetExtension(file.FileName);
            if (!string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase))
                return (false, null, "Only .xlsx files are supported.");

            try
            {
                await using var workbookStream = new MemoryStream();
                await file.CopyToAsync(workbookStream);
                RemoveUnsupportedWorkbookMetadata(workbookStream);
                workbookStream.Position = 0;
                using var workbook = new XLWorkbook(workbookStream);

                var sheet = FindExpensePlanTemplateSheet(workbook, loginDeptCode);
                if (sheet == null)
                {
                    var requiredName = GetDeptSheetName(loginDeptCode);
                    return (false, null,
                        $"No worksheet for your department was found. Expected sheet \"{requiredName}\".");
                }

                var (layout, headerError) = TryResolveExpensePlanTemplateLayout(sheet);
                if (layout == null)
                    return (false, null, headerError!);

                // Resolved before the workbook is read: the reader validates only this
                // department's GL rows, so it needs to know which codes those are.
                var maps = await _s1context.MasMapGlDept
                    .AsNoTracking()
                    .Where(x => x.map_gl_dept_isactive)
                    .Where(x => x.dept_cmb2code == loginDeptCode)
                    .Where(x => !string.IsNullOrWhiteSpace(x.account_code))
                    .Select(x => new { x.map_gl_dept_id, AccountCode = x.account_code!.Trim() })
                    .ToListAsync();

                if (maps.Count == 0)
                    return (false, null, "No active GL mappings were found for your department.");

                var mapByAccountCode = maps
                    .GroupBy(x => x.AccountCode, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                var (readOk, excelRows, seenAccountCodes, readMessage) = ReadExpensePlanTemplate(
                    sheet, layout, mapByAccountCode.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase));
                if (!readOk)
                    return (false, null, readMessage);

                var allMappedAccountCodes = (await _s1context.MasMapGlDept
                    .AsNoTracking()
                    .Where(x => x.map_gl_dept_isactive)
                    .Where(x => !string.IsNullOrWhiteSpace(x.account_code))
                    .Select(x => x.account_code!.Trim())
                    .ToListAsync())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                // A common workbook has every GL on each department sheet. Only the current
                // department's mapped rows participate in the import; other departments' rows
                // are deliberately ignored, regardless of their Excel filter visibility — the
                // reader already dropped them, so excelRows is this department's set. Counts and
                // warnings come from seenAccountCodes, which still holds every code in the sheet.
                var departmentExcelRows = excelRows;
                var ignoredGlCount = seenAccountCodes.Count - departmentExcelRows.Count;
                var unknownCodes = seenAccountCodes
                    .Where(code => !allMappedAccountCodes.Contains(code))
                    .OrderBy(code => code)
                    .ToList();

                var mapIds = maps.Select(x => x.map_gl_dept_id).ToList();
                var previousActualByMapMonth = (await _s1context.TrnExpenses
                    .AsNoTracking()
                    .Where(x => x.expense_isactive)
                    .Where(x => x.expense_year == year - 1)
                    .Where(x => x.expense_month >= 1 && x.expense_month <= 12)
                    .Where(x => mapIds.Contains(x.map_gl_dept_id))
                    .Select(x => new
                    {
                        x.map_gl_dept_id,
                        x.expense_month,
                        ActualAmount = x.expense_actual_freeze ?? x.expense_actual
                    })
                    .ToListAsync())
                    .GroupBy(x => (x.map_gl_dept_id, x.expense_month))
                    .ToDictionary(x => x.Key, x => x.Sum(y => y.ActualAmount));
                var expenseQuery = _s1context.TrnExpenses
                    .AsNoTracking()
                    .Where(x => x.expense_isactive)
                    .Where(x => x.expense_year == year)
                    .Where(x => x.expense_month >= 1 && x.expense_month <= 12)
                    .Where(x => mapIds.Contains(x.map_gl_dept_id));

                var expenses = await expenseQuery.ToListAsync();

                var currentExpenseByMapMonth = expenses
                    .GroupBy(x => (x.map_gl_dept_id, x.expense_month))
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.expense_id).First());

                // Joined against expenseQuery rather than an id list built in memory: a `Contains`
                // over a large list is translated to OPENJSON, which the database rejects at its
                // compatibility level. This pulls versions for every expense in scope, a superset of
                // the latest-per-month ids — the dictionaries below read only the ids they need.
                var versions = await _s1context.TrnExpenseVersion
                    .AsNoTracking()
                    .Join(expenseQuery, v => v.expense_id, e => e.expense_id, (v, e) => v)
                    .ToListAsync();

                var originalByExpense = versions
                    .Where(x => x.expense_version_type == "Original")
                    .GroupBy(x => x.expense_id)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.expense_version_no ?? 0)
                                                    .ThenByDescending(x => x.expense_version_id).First());
                var revisionByExpense = versions
                    .Where(x => x.expense_version_type == "Revision" && x.expense_version_iscurrent)
                    .GroupBy(x => x.expense_id)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.expense_version_no ?? 0)
                                                    .ThenByDescending(x => x.expense_version_id).First());

                var preview = new ExpensePlanImportPreview
                {
                    Year = year,
                    DeptCode = loginDeptCode,
                    SheetName = sheet.Name,
                    IgnoredGlCount = ignoredGlCount,
                    SelectedMonths = selectedMonths
                };
                if (unknownCodes.Count > 0)
                {
                    preview.Warnings.Add(
                        $"Unknown GL code(s) were ignored: {string.Join(", ", unknownCodes.Take(10))}"
                        + (unknownCodes.Count > 10 ? $" (+{unknownCodes.Count - 10} more)" : string.Empty));
                }

                foreach (var map in maps.OrderBy(x => x.AccountCode))
                {
                    var hasExcelRow = departmentExcelRows.TryGetValue(map.AccountCode, out var excelRow);

                    foreach (var month in selectedMonths)
                    {
                        currentExpenseByMapMonth.TryGetValue((map.map_gl_dept_id, month), out var currentExpense);
                        var currentBudget = currentExpense?.expense_plan ?? 0m;
                        originalByExpense.TryGetValue(currentExpense?.expense_id ?? 0, out var currentOriginal);
                        revisionByExpense.TryGetValue(currentExpense?.expense_id ?? 0, out var currentRevision);

                        var importedMonth = hasExcelRow ? excelRow!.Months[month - 1] : ExpensePlanTemplateMonth.Empty;
                        var importedBudget = hasExcelRow ? importedMonth.Budget : 0m;
                        // A blank Budget Rev. cell means the effective revised value is Budget.
                        // This matches the current grid, which displays Budget when no revision exists.
                        var importedBudgetRev = hasExcelRow && importedMonth.BudgetRev.HasValue
                            ? importedMonth.BudgetRev.Value
                            : importedBudget;
                        var currentBudgetRev = currentRevision?.expense_version_amount ?? currentBudget;
                        var currentBudgetRemark = NormalizeRemark(currentOriginal?.expense_version_remark);
                        var currentBudgetRevRemark = NormalizeRemark(currentRevision?.expense_version_remark);
                        // An Excel Note takes priority when provided. An amount-only workbook
                        // otherwise preserves the portal's existing comment, and the preview
                        // only asks for a new comment when neither source has one.
                        var importedBudgetRemark = NormalizeRemark(importedMonth.BudgetRemark) ?? currentBudgetRemark;
                        var importedBudgetRevRemark = NormalizeRemark(importedMonth.BudgetRevRemark) ?? currentBudgetRevRemark;

                        var budgetChanged = currentBudget != importedBudget;
                        var budgetRevChanged = currentBudgetRev != importedBudgetRev;
                        var budgetRemarkChanged = !string.Equals(currentBudgetRemark, importedBudgetRemark, StringComparison.Ordinal);
                        var budgetRevRemarkChanged = !string.Equals(currentBudgetRevRemark, importedBudgetRevRemark, StringComparison.Ordinal);
                        var hasPreviousActual = previousActualByMapMonth.TryGetValue((map.map_gl_dept_id, month), out var previousActual);
                        var isNewPlanAmount = (!hasPreviousActual || previousActual == 0m) && importedBudget > 0m;
                        var isOverFivePercent = hasPreviousActual && previousActual != 0m &&
                            IsOverFivePercent(importedBudget, previousActual);
                        var isBudgetCommentRequired = budgetChanged &&
                            string.IsNullOrWhiteSpace(importedBudgetRemark) &&
                            (isNewPlanAmount || isOverFivePercent);
                        var isBudgetRevCommentRequired = importedBudgetRev != importedBudget &&
                            string.IsNullOrWhiteSpace(importedBudgetRevRemark);

                        if (!budgetChanged && !budgetRevChanged && !budgetRemarkChanged && !budgetRevRemarkChanged)
                        {
                            preview.UnchangedCount++;
                            continue;
                        }

                        var isResetToZero = !hasExcelRow && (currentBudget != 0m || currentBudgetRev != 0m);
                        if (isResetToZero) preview.ResetToZeroCount++;
                        else preview.UpdatedCount++;

                        preview.Rows.Add(new ExpensePlanImportPreviewRow
                        {
                            AccountCode = map.AccountCode,
                            Month = month,
                            CurrentBudget = currentBudget,
                            ImportedBudget = importedBudget,
                            CurrentBudgetRev = currentBudgetRev,
                            ImportedBudgetRev = importedBudgetRev,
                            CurrentBudgetRemark = currentBudgetRemark,
                            ImportedBudgetRemark = importedBudgetRemark,
                            CurrentBudgetRevRemark = currentBudgetRevRemark,
                            ImportedBudgetRevRemark = importedBudgetRevRemark,
                            IsMissingFromWorkbook = !hasExcelRow,
                            BudgetChanged = budgetChanged,
                            BudgetRevChanged = budgetRevChanged,
                            BudgetRemarkChanged = budgetRemarkChanged,
                            BudgetRevRemarkChanged = budgetRevRemarkChanged,
                            IsBudgetCommentRequired = isBudgetCommentRequired,
                            IsBudgetRevCommentRequired = isBudgetRevCommentRequired
                        });
                    }
                }

                preview.Rows = preview.Rows
                    .OrderBy(x => x.Month)
                    .ThenBy(x => x.AccountCode, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return (true, preview, "Preview ready. No Plan values were changed.");
            }
            catch (Exception ex)
            {
                return (false, null, ex.InnerException?.Message ?? ex.Message);
            }
        }

        private static IXLWorksheet? FindExpensePlanTemplateSheet(XLWorkbook workbook, string loginDeptCode)
        {
            var shortName = GetDeptSheetName(loginDeptCode);
            return workbook.Worksheets.FirstOrDefault(x =>
                string.Equals(x.Name.Trim(), loginDeptCode.Trim(), StringComparison.OrdinalIgnoreCase) ||
                string.Equals(x.Name.Trim(), shortName, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Some Excel workbooks include legacy names or validation lists that point at an external
        /// workbook. ClosedXML parses every one while opening the file and rejects malformed ones,
        /// even when the Expense department sheet does not use them. They are not part of this
        /// import contract, so remove them from an in-memory copy before reading the Plan cells.
        /// </summary>
        private static void RemoveUnsupportedWorkbookMetadata(MemoryStream workbookStream)
        {
            workbookStream.Position = 0;
            using var spreadsheet = SpreadsheetDocument.Open(workbookStream, true);
            var workbookPart = spreadsheet.WorkbookPart;
            if (workbookPart == null) return;

            workbookPart.Workbook.DefinedNames?.RemoveAllChildren();
            foreach (var worksheetPart in workbookPart.WorksheetParts)
            {
                worksheetPart.Worksheet.RemoveAllChildren<DataValidations>();
                worksheetPart.Worksheet.Save();
            }
            workbookPart.Workbook.Save();
        }

        private static string GetDeptSheetName(string deptCode)
        {
            var value = deptCode.Trim();
            return value.Length >= 2 ? value[^2..] : value;
        }

        private static (bool success, List<int> months, string message) NormalizeExpensePlanImportMonths(List<int>? months)
        {
            // The page sends its explicit selection. A missing value keeps older callers
            // compatible by importing all months.
            var selectedMonths = months == null
                ? Enumerable.Range(1, 12).ToList()
                : months.Distinct().OrderBy(x => x).ToList();

            if (selectedMonths.Count == 0)
                return (false, new List<int>(), "Select at least one month to import.");
            if (selectedMonths.Any(x => x < 1 || x > 12))
                return (false, new List<int>(), "One or more selected import months are invalid.");

            return (true, selectedMonths, string.Empty);
        }

        private static (ExpensePlanTemplateLayout? layout, string? error) TryResolveExpensePlanTemplateLayout(IXLWorksheet sheet)
        {
            if (!string.Equals(sheet.Cell(4, 1).GetString().Trim(), "Account Code", StringComparison.OrdinalIgnoreCase))
                return (null, "Invalid template: cell A4 must be \"Account Code\".");

            var simpleMonths = new List<(string Label, int BudgetColumn, int BudgetRevColumn)>();
            var simpleMatches = true;
            for (var month = 0; month < 12; month++)
            {
                var label = LegacyExpensePlanTemplateMonths[month].Label;
                var budgetColumn = 5 + (month * 3);
                var budgetRevColumn = budgetColumn + 1;
                if (!string.Equals(sheet.Cell(4, budgetColumn).GetString().Trim(), $"{label} Plan", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(sheet.Cell(4, budgetRevColumn).GetString().Trim(), $"{label} Revision", StringComparison.OrdinalIgnoreCase))
                {
                    simpleMatches = false;
                    break;
                }
                simpleMonths.Add((label, budgetColumn, budgetRevColumn));
            }
            if (simpleMatches)
                return (new ExpensePlanTemplateLayout(5, simpleMonths), null);

            var legacyMatches = LegacyExpensePlanTemplateMonths.All(month =>
                string.Equals(sheet.Cell(4, month.BudgetColumn).GetString().Trim(), month.Label, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(sheet.Cell(5, month.BudgetColumn).GetString().Trim(), "Budget", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(sheet.Cell(5, month.BudgetRevColumn).GetString().Trim(), "Budget Rev.", StringComparison.OrdinalIgnoreCase));

            return legacyMatches
                ? (new ExpensePlanTemplateLayout(6, LegacyExpensePlanTemplateMonths), null)
                : (null, "Invalid template: use the downloaded Plan / Revision template or the original Budget Expense template.");
        }

        /// <param name="relevantAccountCodes">
        /// The importing department's mapped GL codes. Rows outside this set are recorded in
        /// seenAccountCodes (so IgnoredGlCount and the unknown-code warning stay accurate) but
        /// their cells are never read. A shared workbook lists every GL on each department's
        /// sheet, so a stray "-" or space in a GL this department does not use must not block
        /// the import — validating it before knowing whether it mattered was the old behaviour.
        /// </param>
        private static (bool success, Dictionary<string, ExpensePlanTemplateRow> rows,
                        HashSet<string> seenAccountCodes, string message)
            ReadExpensePlanTemplate(
                IXLWorksheet sheet,
                ExpensePlanTemplateLayout layout,
                IReadOnlySet<string> relevantAccountCodes)
        {
            var rows = new Dictionary<string, ExpensePlanTemplateRow>(StringComparer.OrdinalIgnoreCase);
            var seenAccountCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var lastRow = sheet.LastRowUsed()?.RowNumber() ?? layout.FirstDataRow - 1;

            for (var rowNumber = layout.FirstDataRow; rowNumber <= lastRow; rowNumber++)
            {
                var accountCode = sheet.Cell(rowNumber, 1).GetFormattedString().Trim();
                if (string.IsNullOrWhiteSpace(accountCode)) continue;

                seenAccountCodes.Add(accountCode);

                if (!relevantAccountCodes.Contains(accountCode)) continue;

                if (rows.ContainsKey(accountCode))
                    return (false, rows, seenAccountCodes,
                        $"Duplicate GL code \"{accountCode}\" found in row {rowNumber}.");

                var row = new ExpensePlanTemplateRow { AccountCode = accountCode };
                for (var month = 0; month < layout.Months.Count; month++)
                {
                    var (_, budgetColumn, budgetRevColumn) = layout.Months[month];
                    var budgetCell = sheet.Cell(rowNumber, budgetColumn);
                    var budgetRevCell = sheet.Cell(rowNumber, budgetRevColumn);

                    if (!TryReadExcelAmount(budgetCell, out var budget, out var budgetError))
                        return (false, rows, seenAccountCodes,
                            $"Invalid Plan for GL \"{accountCode}\", {layout.Months[month].Label}: {budgetError}");
                    if (!TryReadNullableExcelAmount(budgetRevCell, out var budgetRev, out var budgetRevError))
                        return (false, rows, seenAccountCodes,
                            $"Invalid Revision for GL \"{accountCode}\", {layout.Months[month].Label}: {budgetRevError}");
                    if (budget < 0 || (budgetRev.HasValue && budgetRev.Value < 0))
                        return (false, rows, seenAccountCodes,
                            $"Negative plan values are not allowed (GL \"{accountCode}\", {layout.Months[month].Label}).");

                    row.Months.Add(new ExpensePlanTemplateMonth
                    {
                        Budget = budget,
                        BudgetRev = budgetRev,
                        BudgetRemark = ReadExcelCellNote(budgetCell),
                        BudgetRevRemark = ReadExcelCellNote(budgetRevCell)
                    });
                }

                rows.Add(accountCode, row);
            }

            if (rows.Count == 0)
                return (false, rows, seenAccountCodes,
                    seenAccountCodes.Count == 0
                        ? "No GL account rows were found in the worksheet."
                        : "No GL account rows for your department were found in the worksheet.");

            return (true, rows, seenAccountCodes, string.Empty);
        }

        private static bool TryReadExcelAmount(IXLCell cell, out decimal amount, out string error)
        {
            amount = 0m;
            error = string.Empty;
            if (cell.IsEmpty()) return true;
            if (!cell.TryGetValue<double>(out var value) || double.IsNaN(value) || double.IsInfinity(value))
            {
                error = "must be a number";
                return false;
            }

            amount = Math.Round((decimal)value, 4);
            return true;
        }

        private static bool TryReadNullableExcelAmount(IXLCell cell, out decimal? amount, out string error)
        {
            amount = null;
            error = string.Empty;
            if (cell.IsEmpty()) return true;
            if (!cell.TryGetValue<double>(out var value) || double.IsNaN(value) || double.IsInfinity(value))
            {
                error = "must be a number";
                return false;
            }

            amount = Math.Round((decimal)value, 4);
            return true;
        }

        private static string? ReadExcelCellNote(IXLCell cell)
        {
            var note = cell.GetComment().Text?.Trim();
            if (string.IsNullOrWhiteSpace(note)) return null;
            return note.Length <= 255 ? note : note[..255];
        }

        private static string? NormalizeRemark(string? value)
            => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private sealed class ExpensePlanTemplateRow
        {
            public string AccountCode { get; set; } = string.Empty;
            public List<ExpensePlanTemplateMonth> Months { get; } = new();
        }

        private sealed class ExpensePlanTemplateLayout
        {
            public ExpensePlanTemplateLayout(int firstDataRow, IReadOnlyList<(string Label, int BudgetColumn, int BudgetRevColumn)> months)
            {
                FirstDataRow = firstDataRow;
                Months = months;
            }

            public int FirstDataRow { get; }
            public IReadOnlyList<(string Label, int BudgetColumn, int BudgetRevColumn)> Months { get; }
        }

        private sealed class ExpensePlanTemplateMonth
        {
            public static readonly ExpensePlanTemplateMonth Empty = new();
            public decimal Budget { get; init; }
            public decimal? BudgetRev { get; init; }
            public string? BudgetRemark { get; init; }
            public string? BudgetRevRemark { get; init; }
        }
    }
}

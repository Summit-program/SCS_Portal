using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl
{
    // ── Import DTOs ───────────────────────────────────────────────────────────
    // The preview is echoed back verbatim on confirm, so these double as the write payload.

    public class OtImportWeekInfo
    {
        public int       WeekNo    { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate   { get; set; }
    }

    public class OtImportRow
    {
        public string DeptCode  { get; set; } = string.Empty;
        public string DeptLabel { get; set; } = string.Empty;

        /// True when the period has no TrnOTMonth for this department yet.
        public bool IsNew { get; set; }

        // ── Weekly, index 0–3 = Wk1–Wk4 ───────────────────────────────────────
        public int[]     WeekPlanMan      { get; set; } = new int[4];
        public int[]     WeekPlanOtMan    { get; set; } = new int[4];
        public decimal[] WeekPlanHours    { get; set; } = new decimal[4];
        public decimal[] WeekPlanAmount   { get; set; } = new decimal[4];
        public int[]     WeekActualMan    { get; set; } = new int[4];
        public decimal[] WeekActualHours  { get; set; } = new decimal[4];
        public decimal[] WeekActualAmount { get; set; } = new decimal[4];

        // ── Monthly (authoritative — written last, see ConfirmOtImportAsync) ──
        public int     MonthPlanMan       { get; set; }
        public int     MonthPlanOtMan     { get; set; }
        public decimal MonthPlanHours     { get; set; }
        public decimal MonthPlanAmount    { get; set; }
        public decimal MonthActualAvgMan  { get; set; }
        public int     MonthActualMan     { get; set; }
        public decimal MonthActualHours   { get; set; }
        public decimal MonthActualAmount  { get; set; }
    }

    public class OtImportPreview
    {
        public int    Year       { get; set; }
        public int    Month      { get; set; }
        public string SheetName  { get; set; } = string.Empty;
        /// The month tag found in the sheet's header row, e.g. "AUG".
        public string MonthLabel { get; set; } = string.Empty;

        /// False when the sheet had no monthly block for this period — the monthly figures are
        /// then left to the week roll-up instead of being stamped over with zeroes.
        public bool HasMonthlyBlock { get; set; }

        public List<OtImportWeekInfo> Weeks            { get; set; } = new();
        public List<OtImportRow>      Rows             { get; set; } = new();
        public List<string>           UnmatchedLabels  { get; set; } = new();
        public List<string>           Warnings         { get; set; } = new();
    }

    public partial class BudgetControlService
    {
        // Header rows of the "OT yy" sheet: row 2 carries the month tag and the week's date
        // label, row 3 the merged group captions (Plan / Changes / Actual), row 4 the column
        // names. Data occupies rows 5–31.
        private const int OtSheetGroupRow  = 3;
        private const int OtSheetLabelRow  = 2;
        private const int OtSheetFirstData = 5;
        private const int OtSheetLastData  = 31;

        /// Column B labels → dept_cmb2code. The sheet writes PD as "PD (Office)"; everything
        /// else is the bare two-letter code.
        private static readonly Dictionary<string, string> OtSheetDeptCodes =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["AF"] = "02AF", ["HR"] = "03HR", ["GA"] = "04GA", ["SE"] = "05SE",
                ["IT"] = "06IT", ["PU"] = "07PU", ["MK"] = "08MK", ["WH"] = "09WH",
                ["PN"] = "10PN", ["EN"] = "11EN", ["TL"] = "12TL", ["TC"] = "13TC",
                ["MN"] = "14MN", ["QC"] = "15QC", ["QA"] = "16QA",
                ["PD (Office)"] = "17PD", ["PD"] = "17PD",
                ["FM"] = "18FM", ["TP"] = "19TP", ["CT"] = "20CT", ["FI"] = "21FI",
            };

        private static readonly string[] OtSheetMonthTags =
            { "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC" };

        // "Wk2 (13-19/7/26)" → week number 2, 13 Jul 2026 → 19 Jul 2026.
        private static readonly Regex OtWeekNoRegex =
            new(@"Wk\s*(\d)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OtWeekRangeRegex =
            new(@"Wk\s*\d\s*\(\s*(\d{1,2})\s*-\s*(\d{1,2})\s*/\s*(\d{1,2})\s*/\s*(\d{2,4})\s*\)",
                RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// A merged caption on row 3 together with the columns it spans.
        private sealed record OtHeaderGroup(string Text, int FirstCol, int LastCol)
        {
            public int Width => LastCol - FirstCol + 1;
        }

        /// <summary>
        /// Parses the budget workbook's "OT yy" sheet for one period and reports what would be
        /// written, without touching the database. The result is handed straight back to
        /// ConfirmOtImportAsync, so what the user approves is exactly what gets saved.
        /// </summary>
        public async Task<(bool success, OtImportPreview? preview, string message)>
            PreviewOtImportAsync(IFormFile file, int year, int month)
        {
            if (file == null || file.Length == 0)
                return (false, null, "No file uploaded.");
            if (month < 1 || month > 12)
                return (false, null, "Invalid month.");

            // A frozen period is a closed snapshot — importing would silently rewrite it.
            var isFrozen = await _s1context.TrnOTMonth
                .AnyAsync(m => m.ot_month_budget_year  == year
                            && m.ot_month_budget_month == month
                            && m.ot_month_isactive     == true
                            && m.ot_month_isfrozen     == true);
            if (isFrozen)
                return (false, null, "This period is frozen. UnFreeze it before importing.");

            var preview = new OtImportPreview { Year = year, Month = month };
            var monthTag = OtSheetMonthTags[month - 1];
            preview.MonthLabel = monthTag;

            try
            {
                using var stream = file.OpenReadStream();
                using var wb = new XLWorkbook(stream);

                var sheetName = $"OT {year % 100:D2}";
                if (!wb.Worksheets.Contains(sheetName))
                    return (false, null, $"Sheet \"{sheetName}\" not found in the workbook.");
                var ws = wb.Worksheet(sheetName);
                preview.SheetName = sheetName;

                var groups = ReadOtHeaderGroups(ws);

                // Weekly = Plan(4) + Actual(5) back to back; monthly = PLAN(4) + Changes(4) +
                // Actual(6), or PLAN(4) + Actual(6) for the months that carry no Changes block.
                var weeklyBlocks = new List<(OtHeaderGroup plan, OtHeaderGroup actual)>();
                OtHeaderGroup? monthPlan = null, monthActual = null;

                for (int i = 0; i < groups.Count - 1; i++)
                {
                    var g = groups[i];
                    if (!g.Text.StartsWith("plan", StringComparison.OrdinalIgnoreCase) || g.Width != 4)
                        continue;

                    // The "… Before Adjust …" columns are a historical comparison, not live data.
                    var tag = FindMonthTag(ws, g.FirstCol, g.LastCol, out var rawLabel);
                    if (tag != monthTag) continue;
                    if (rawLabel.Contains("Before Adjust", StringComparison.OrdinalIgnoreCase)) continue;

                    var next = groups[i + 1];
                    if (next.FirstCol != g.LastCol + 1) continue;

                    if (next.Text.StartsWith("actual", StringComparison.OrdinalIgnoreCase) && next.Width == 5)
                    {
                        weeklyBlocks.Add((g, next));
                    }
                    else if (next.Text.StartsWith("changes", StringComparison.OrdinalIgnoreCase) && next.Width == 4
                             && i + 2 < groups.Count
                             && groups[i + 2].FirstCol == next.LastCol + 1
                             && groups[i + 2].Text.StartsWith("actual", StringComparison.OrdinalIgnoreCase)
                             && groups[i + 2].Width == 6)
                    {
                        monthPlan = g; monthActual = groups[i + 2];
                    }
                    else if (next.Text.StartsWith("actual", StringComparison.OrdinalIgnoreCase) && next.Width == 6)
                    {
                        monthPlan = g; monthActual = next;
                    }
                }

                if (weeklyBlocks.Count == 0 && monthPlan == null)
                    return (false, null, $"No \"{monthTag}\" data blocks found in sheet \"{sheetName}\".");

                // ── Week numbers + date ranges from the row-2 labels ──────────
                var weekBlockByNo = new Dictionary<int, (OtHeaderGroup plan, OtHeaderGroup actual)>();
                for (int i = 0; i < weeklyBlocks.Count; i++)
                {
                    var (plan, actual) = weeklyBlocks[i];
                    var label = ReadLabel(ws, plan.FirstCol, actual.LastCol);

                    var m = OtWeekNoRegex.Match(label);
                    var weekNo = m.Success ? int.Parse(m.Groups[1].Value) : i + 1;
                    if (weekNo < 1 || weekNo > 4 || weekBlockByNo.ContainsKey(weekNo)) weekNo = i + 1;
                    if (weekNo < 1 || weekNo > 4) continue;

                    weekBlockByNo[weekNo] = (plan, actual);
                    preview.Weeks.Add(ParseWeekDates(label, weekNo, year, month, preview.Warnings));
                }
                preview.Weeks = preview.Weeks.OrderBy(w => w.WeekNo).ToList();

                if (weeklyBlocks.Count != 4)
                    preview.Warnings.Add($"Found {weeklyBlocks.Count} weekly block(s) for {monthTag} instead of 4.");
                preview.HasMonthlyBlock = monthPlan != null && monthActual != null;
                if (!preview.HasMonthlyBlock)
                    preview.Warnings.Add($"No monthly block found for {monthTag} — monthly figures will be rolled up from the weeks instead.");

                // ── Rows ──────────────────────────────────────────────────────
                foreach (var rowNo in Enumerable.Range(OtSheetFirstData, OtSheetLastData - OtSheetFirstData + 1))
                {
                    var label = ws.Cell(rowNo, 2).GetString().Trim();
                    if (label.Length == 0) continue;
                    if (label.StartsWith("Total", StringComparison.OrdinalIgnoreCase)) continue;

                    if (!OtSheetDeptCodes.TryGetValue(label, out var deptCode))
                    {
                        preview.UnmatchedLabels.Add(label);
                        continue;
                    }

                    var row = new OtImportRow { DeptCode = deptCode, DeptLabel = label };

                    foreach (var (weekNo, block) in weekBlockByNo)
                    {
                        var i = weekNo - 1;
                        // Plan offsets 0–3; Actual Man/Hrs/Baht at 0,1,3 (the two "% per plan"
                        // columns are formulas and are recomputed by the dashboard).
                        row.WeekPlanMan[i]      = GetInt(ws, rowNo, block.plan.FirstCol + 0);
                        row.WeekPlanOtMan[i]    = GetInt(ws, rowNo, block.plan.FirstCol + 1);
                        row.WeekPlanHours[i]    = GetDec(ws, rowNo, block.plan.FirstCol + 2);
                        row.WeekPlanAmount[i]   = GetDec(ws, rowNo, block.plan.FirstCol + 3);
                        row.WeekActualMan[i]    = GetInt(ws, rowNo, block.actual.FirstCol + 0);
                        row.WeekActualHours[i]  = GetDec(ws, rowNo, block.actual.FirstCol + 1);
                        row.WeekActualAmount[i] = GetDec(ws, rowNo, block.actual.FirstCol + 3);
                    }

                    if (monthPlan != null && monthActual != null)
                    {
                        row.MonthPlanMan      = GetInt(ws, rowNo, monthPlan.FirstCol + 0);
                        row.MonthPlanOtMan    = GetInt(ws, rowNo, monthPlan.FirstCol + 1);
                        row.MonthPlanHours    = GetDec(ws, rowNo, monthPlan.FirstCol + 2);
                        row.MonthPlanAmount   = GetDec(ws, rowNo, monthPlan.FirstCol + 3);
                        // Actual: Avg Man, Man, Hrs, %per plan, Baht, %per plan
                        row.MonthActualAvgMan = GetDec(ws, rowNo, monthActual.FirstCol + 0);
                        row.MonthActualMan    = GetInt(ws, rowNo, monthActual.FirstCol + 1);
                        row.MonthActualHours  = GetDec(ws, rowNo, monthActual.FirstCol + 2);
                        row.MonthActualAmount = GetDec(ws, rowNo, monthActual.FirstCol + 4);
                    }

                    preview.Rows.Add(row);
                }
            }
            catch (Exception ex)
            {
                return (false, null, $"Failed to read file: {ex.InnerException?.Message ?? ex.Message}");
            }

            if (preview.Rows.Count == 0)
                return (false, null, "No department rows could be read from the sheet.");

            var existing = await _s1context.TrnOTMonth
                .AsNoTracking()
                .Where(m => m.ot_month_budget_year  == year
                         && m.ot_month_budget_month == month
                         && m.ot_month_isactive     == true)
                .Select(m => m.dept_cmb2code)
                .ToListAsync();
            var existingSet = existing.ToHashSet();
            foreach (var r in preview.Rows) r.IsNew = !existingSet.Contains(r.DeptCode);

            return (true, preview, "");
        }

        // ── Sheet-reading helpers ─────────────────────────────────────────────

        private static List<OtHeaderGroup> ReadOtHeaderGroups(IXLWorksheet ws)
        {
            var groups = new List<OtHeaderGroup>();
            foreach (var range in ws.MergedRanges)
            {
                var first = range.RangeAddress.FirstAddress;
                if (first.RowNumber != OtSheetGroupRow) continue;

                var text = ws.Cell(OtSheetGroupRow, first.ColumnNumber).GetString().Trim();
                if (text.Length == 0) continue;

                groups.Add(new OtHeaderGroup(text, first.ColumnNumber, range.RangeAddress.LastAddress.ColumnNumber));
            }
            return groups.OrderBy(g => g.FirstCol).ToList();
        }

        /// Finds the JAN…DEC tag written above a block, and hands back the full row-2 text
        /// so callers can also spot markers like "Before Adjust".
        private static string? FindMonthTag(IXLWorksheet ws, int firstCol, int lastCol, out string rawLabel)
        {
            rawLabel = ReadLabel(ws, firstCol, lastCol);
            foreach (var part in rawLabel.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var tag = part.Trim().ToUpperInvariant();
                if (tag.Length >= 3 && OtSheetMonthTags.Contains(tag[..3])) return tag[..3];
            }
            return null;
        }

        private static string ReadLabel(IXLWorksheet ws, int firstCol, int lastCol)
        {
            var parts = new List<string>();
            for (int c = firstCol; c <= lastCol; c++)
            {
                var s = ws.Cell(OtSheetLabelRow, c).GetString().Trim();
                if (s.Length > 0) parts.Add(s);
            }
            return string.Join(" ", parts);
        }

        /// The sheet's week captions are hand-maintained and go stale (an August block can still
        /// read "1-12/7/26"), so a range is only accepted when its month and year match the
        /// period being imported. A mismatch is reported rather than silently applied.
        private static OtImportWeekInfo ParseWeekDates(
            string label, int weekNo, int year, int month, List<string> warnings)
        {
            var info = new OtImportWeekInfo { WeekNo = weekNo };

            var m = OtWeekRangeRegex.Match(label);
            if (!m.Success)
            {
                warnings.Add($"Wk{weekNo}: no date range in the header — week dates left unchanged.");
                return info;
            }

            var d1 = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            var d2 = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            var mm = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            var yy = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
            var yyyy = yy < 100 ? 2000 + yy : yy;

            if (mm != month || yyyy != year)
            {
                warnings.Add($"Wk{weekNo}: header reads {d1}-{d2}/{mm}/{yy}, which is not the period being imported — week dates left unchanged.");
                return info;
            }

            var lastDay = DateTime.DaysInMonth(year, month);
            if (d1 < 1 || d2 < 1 || d1 > lastDay || d2 > lastDay || d2 < d1)
            {
                warnings.Add($"Wk{weekNo}: header date range {d1}-{d2} is not valid for this month — week dates left unchanged.");
                return info;
            }

            info.StartDate = new DateTime(year, month, d1);
            info.EndDate   = new DateTime(year, month, d2);
            return info;
        }

        private static decimal GetDec(IXLWorksheet ws, int row, int col)
        {
            var cell = ws.Cell(row, col);
            if (cell.TryGetValue<double>(out var d) && !double.IsNaN(d) && !double.IsInfinity(d))
                return Math.Round((decimal)d, 4);
            return 0m;
        }

        private static int GetInt(IXLWorksheet ws, int row, int col)
        {
            var cell = ws.Cell(row, col);
            if (cell.TryGetValue<double>(out var d) && !double.IsNaN(d) && !double.IsInfinity(d))
                return (int)Math.Round(d);
            return 0;
        }
    }
}

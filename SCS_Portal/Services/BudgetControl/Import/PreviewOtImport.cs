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

        /// The range the sheet actually wrote, e.g. "1-12/7/26", when its month or year did not
        /// match the period being imported and the day numbers had to be moved onto it. Null when
        /// the header was already correct. Surfaced in the preview so the shift is never silent.
        public string? CorrectedFrom { get; set; }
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

        /// The sheet's "Comment Actual <MON>" text for this department. Empty when the cell was
        /// blank — an empty comment never overwrites what is already in the portal.
        public string Comment { get; set; } = string.Empty;

        /// The sheet's "Comment <MON> vs <PREV> revised" text for this department. Same rule:
        /// empty never overwrites.
        public string CommentCompare { get; set; } = string.Empty;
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

        // ── Which figures the sheet carried (see OtImportPlanScope / OtImportActualScope) ──
        // Displayed by the preview modal so the user can see what will be left untouched.
        // The write path re-derives these from the rows rather than trusting them.

        /// Index 0–3 = Wk1–Wk4. A week the sheet had no figures for is skipped, not zeroed.
        public bool[] WeekPlanProvided      { get; set; } = new bool[4];
        /// The monthly PLAN block carried figures.
        public bool   MonthPlanProvided     { get; set; }

        /// Index 0–3 = Wk1–Wk4.
        public bool[] WeekActualProvided     { get; set; } = new bool[4];
        public bool   MonthActualManProvided { get; set; }
        public bool   MonthActualAmountProvided { get; set; }

        /// False when the sheet has no "Comment Actual <MON>" column for this period — the
        /// comments already in the portal are then left exactly as they are.
        public bool   CommentColumnFound  { get; set; }
        /// The header text the column was matched on, e.g. "Comment Actual Jul".
        public string CommentColumnHeader { get; set; } = string.Empty;

        /// Same pair for the "Comment <MON> vs <PREV> revised" column.
        public bool   CompareCommentColumnFound  { get; set; }
        /// The header text the column was matched on, e.g. "Comment Jul vs Jun revised".
        public string CompareCommentColumnHeader { get; set; } = string.Empty;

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
        private const int OtSheetHeaderRow = 4;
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

        // "Comment Actual Jul" → JUL. Anchored so that the neighbouring "Comment Jul vs Jun
        // revised" column — a different thing, comparing two months' plans — never matches:
        // the month tag has to come straight after the word "Actual".
        private static readonly Regex OtCommentActualRegex =
            new(@"^\s*Comment\s+Actual\s+([A-Za-z]{3})", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // "Comment Jul vs Jun revised" → JUL. The counterpart of the regex above: no "Actual"
        // after "Comment", and the month tag being compared against has to be there too, so the
        // two columns can never be mistaken for one another.
        private static readonly Regex OtCommentCompareRegex =
            new(@"^\s*Comment\s+([A-Za-z]{3})\s+vs\s+([A-Za-z]{3})\s+revised",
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

                var ws = FindOtWorksheet(wb, year);
                if (ws == null)
                {
                    var names = wb.Worksheets.Select(s => $"\"{s.Name}\"").ToList();
                    return (false, null,
                        "No OT sheet found in the workbook — expected a sheet named \"OT\" "
                        + $"(or \"OT {year % 100:D2}\"). Sheets in this file: "
                        + (names.Count > 0 ? string.Join(", ", names) : "none") + ".");
                }
                preview.SheetName = ws.Name;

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
                    return (false, null, $"No \"{monthTag}\" data blocks found in sheet \"{ws.Name}\".");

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
                    preview.Weeks.Add(ParseWeekDates(label, weekNo, year, month, monthTag, preview.Warnings));
                }
                preview.Weeks = preview.Weeks.OrderBy(w => w.WeekNo).ToList();

                if (weeklyBlocks.Count != 4)
                    preview.Warnings.Add($"Found {weeklyBlocks.Count} weekly block(s) for {monthTag} instead of 4.");

                ValidateOtWeekCoverage(preview.Weeks, year, month, monthTag, preview.Warnings);
                preview.HasMonthlyBlock = monthPlan != null && monthActual != null;
                if (!preview.HasMonthlyBlock)
                    preview.Warnings.Add($"No monthly block found for {monthTag} — monthly figures will be rolled up from the weeks instead.");

                // ── "Comment Actual <MON>" ────────────────────────────────────
                var commentCol = FindOtCommentColumn(ws, monthTag, out var commentHeader);
                preview.CommentColumnFound  = commentCol > 0;
                preview.CommentColumnHeader = commentHeader;

                // ── "Comment <MON> vs <PREV> revised" ─────────────────────────
                var compareCol = FindOtCompareCommentColumn(ws, monthTag, out var compareHeader);
                preview.CompareCommentColumnFound  = compareCol > 0;
                preview.CompareCommentColumnHeader = compareHeader;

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

                    if (commentCol > 0)
                        row.Comment = TrimOtRemark(GetMergedAwareString(ws, rowNo, commentCol)) ?? string.Empty;

                    if (compareCol > 0)
                        row.CommentCompare = TrimOtRemark(GetMergedAwareString(ws, rowNo, compareCol)) ?? string.Empty;

                    preview.Rows.Add(row);
                }
            }
            catch (Exception ex)
            {
                return (false, null, $"Failed to read file: {ex.InnerException?.Message ?? ex.Message}");
            }

            if (preview.Rows.Count == 0)
                return (false, null, "No department rows could be read from the sheet.");

            // The sheet's Actual columns stay empty until the month closes, and empty reads as 0.
            // Report which ones carried nothing so the user sees — before approving — that those
            // figures will be left as they are instead of being zeroed.
            var actualScope = ResolveOtImportActualScope(preview.Rows);
            preview.WeekActualProvided        = actualScope.Week;
            preview.MonthActualManProvided    = actualScope.MonthMan;
            preview.MonthActualAmountProvided = actualScope.MonthAmount;

            // Plan follows the same rule as Actual: a week the sheet carried nothing for is left
            // alone rather than zeroed (see OtImportPlanScope).
            var planScope = ResolveOtImportPlanScope(preview.Rows);
            preview.WeekPlanProvided  = planScope.Week;
            preview.MonthPlanProvided = planScope.Month;

            var blankPlanWeeks = Enumerable.Range(1, 4)
                .Where(no => !planScope.Week[no - 1])
                .ToList();
            if (blankPlanWeeks.Count == 4)
                preview.Warnings.Add($"No weekly Plan figures for {monthTag} in the sheet — the weekly Plan already in the portal is kept, not zeroed.");
            else if (blankPlanWeeks.Count > 0)
                preview.Warnings.Add($"No Plan figures for {string.Join(", ", blankPlanWeeks.Select(n => $"Wk{n}"))} in the sheet — those weeks keep the Plan already in the portal.");

            // Only complain about weeks the sheet actually had a block for — a missing block is
            // already reported separately.
            var blankWeeks = preview.Weeks
                .Select(w => w.WeekNo)
                .Where(no => no >= 1 && no <= 4 && !actualScope.Week[no - 1])
                .OrderBy(no => no)
                .ToList();
            if (blankWeeks.Count > 0)
                preview.Warnings.Add($"No Actual figures for {string.Join(", ", blankWeeks.Select(n => $"Wk{n}"))} in the sheet — the Actual already in the portal is kept, not overwritten.");

            if (preview.HasMonthlyBlock && !actualScope.MonthAmount)
                preview.Warnings.Add("No monthly Actual Hrs / Baht in the sheet — the values already in the portal are kept, not overwritten.");
            if (preview.HasMonthlyBlock && !actualScope.MonthMan)
                preview.Warnings.Add("No monthly Actual Man / Avg Man in the sheet — the values already in the portal are kept, not overwritten.");

            // Same rule for Comment: only a non-empty cell overwrites, so an absent or empty
            // column leaves whatever HR or Accounting typed in the dashboard intact.
            var commentCount = preview.Rows.Count(r => !string.IsNullOrWhiteSpace(r.Comment));
            if (!preview.CommentColumnFound)
                preview.Warnings.Add($"No \"Comment Actual {monthTag}\" column in the sheet — comments in the portal are left as they are.");
            else if (commentCount == 0)
                preview.Warnings.Add($"\"{preview.CommentColumnHeader}\" is empty for every department — comments in the portal are left as they are.");

            var compareCount = preview.Rows.Count(r => !string.IsNullOrWhiteSpace(r.CommentCompare));
            if (!preview.CompareCommentColumnFound)
                preview.Warnings.Add($"No \"Comment {monthTag} vs … revised\" column in the sheet — those comments in the portal are left as they are.");
            else if (compareCount == 0)
                preview.Warnings.Add($"\"{preview.CompareCommentColumnHeader}\" is empty for every department — those comments in the portal are left as they are.");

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

        /// Locates the OT sheet. A plain "OT" wins outright — that is what the maintained
        /// workbook uses; the year-suffixed forms ("OT 26", "OT26", "OT 2026") are still
        /// accepted for older files that keep one sheet per year, preferring the year being
        /// imported. Null when the workbook carries no OT sheet at all.
        private static IXLWorksheet? FindOtWorksheet(XLWorkbook wb, int year)
        {
            static string Norm(string s) => s.Trim();

            var sheets = wb.Worksheets.ToList();

            var plain = sheets.FirstOrDefault(s =>
                Norm(s.Name).Equals("OT", StringComparison.OrdinalIgnoreCase));
            if (plain != null) return plain;

            // "OT 26" / "OT26" / "OT 2026" for the period's own year.
            var yy = year % 100;
            var forYear = sheets.FirstOrDefault(s =>
            {
                var m = Regex.Match(Norm(s.Name), @"^OT\s*(\d{2}|\d{4})$", RegexOptions.IgnoreCase);
                if (!m.Success) return false;
                var n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                return n == yy || n == year;
            });
            if (forYear != null) return forYear;

            // Any remaining OT-shaped sheet, so a mismatched year still imports rather than
            // failing outright — the month block itself is what the parse keys on.
            return sheets.FirstOrDefault(s =>
                Regex.IsMatch(Norm(s.Name), @"^OT\s*\d*$", RegexOptions.IgnoreCase));
        }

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

        /// The sheet's week captions are hand-maintained: a month's block gets copied, the day
        /// numbers are updated, and the month token behind them is left as it was — which is why
        /// an August block still reads "1-12/7/26". The days are the part the author actually
        /// maintains, so they are taken at face value and applied to the period being imported,
        /// with the original text reported so the shift shows up in the preview. Days that cannot
        /// be a range in that month are still refused outright.
        private static OtImportWeekInfo ParseWeekDates(
            string label, int weekNo, int year, int month, string monthTag, List<string> warnings)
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

            var lastDay = DateTime.DaysInMonth(year, month);
            if (d1 < 1 || d2 < 1 || d1 > lastDay || d2 > lastDay || d2 < d1)
            {
                warnings.Add($"Wk{weekNo}: header date range {d1}-{d2} is not a valid range for {monthTag} {year} — week dates left unchanged.");
                return info;
            }

            if (mm != month || yyyy != year)
            {
                info.CorrectedFrom = $"{d1}-{d2}/{mm}/{yy}";
                warnings.Add($"Wk{weekNo}: header still reads {d1}-{d2}/{mm}/{yy} — days {d1}–{d2} were applied to {monthTag} {year} instead. Check the workbook.");
            }

            info.StartDate = new DateTime(year, month, d1);
            info.EndDate   = new DateTime(year, month, d2);
            return info;
        }

        /// Cross-checks the weeks against each other and against the month once they are all
        /// parsed: a half-updated block shows up here as an overlap or a hole, which is far
        /// cheaper to catch now than after a department's hours have landed in the wrong week.
        private static void ValidateOtWeekCoverage(
            List<OtImportWeekInfo> weeks, int year, int month, string monthTag, List<string> warnings)
        {
            var dated = weeks
                .Where(w => w.StartDate.HasValue && w.EndDate.HasValue)
                .OrderBy(w => w.WeekNo)
                .ToList();

            if (dated.Count == 0) return;

            for (int i = 1; i < dated.Count; i++)
            {
                var prev = dated[i - 1];
                var cur  = dated[i];

                if (cur.StartDate!.Value <= prev.EndDate!.Value)
                {
                    warnings.Add($"Wk{cur.WeekNo} starts on day {cur.StartDate.Value.Day} but Wk{prev.WeekNo} runs to day {prev.EndDate.Value.Day} — the weeks overlap.");
                }
            }

            var lastDay = DateTime.DaysInMonth(year, month);
            var covered = new bool[lastDay + 2];

            foreach (var w in dated)
                for (var d = w.StartDate!.Value.Day; d <= w.EndDate!.Value.Day; d++)
                    covered[d] = true;

            var missing = Enumerable.Range(1, lastDay).Where(d => !covered[d]).ToList();
            if (missing.Count > 0)
            {
                warnings.Add($"{missing.Count} day(s) of {monthTag} {year} are in no week: {FormatDayRanges(missing)}. Any OT on those days has nowhere to go.");
            }
        }

        /// 29, 30 → "29–30"; 3, 5, 6 → "3, 5–6".
        private static string FormatDayRanges(List<int> days)
        {
            var parts = new List<string>();
            for (int i = 0; i < days.Count;)
            {
                int start = days[i], end = start;
                while (i + 1 < days.Count && days[i + 1] == end + 1) { end = days[++i]; }
                parts.Add(start == end ? $"{start}" : $"{start}–{end}");
                i++;
            }
            return string.Join(", ", parts);
        }

        /// The column holding this period's "Comment Actual" text, or 0 when the sheet has none.
        /// Lives on the header row rather than the merged caption row, so it is found by scanning
        /// row 4 outright instead of going through ReadOtHeaderGroups.
        private static int FindOtCommentColumn(IXLWorksheet ws, string monthTag, out string header)
        {
            header = string.Empty;
            var lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;

            for (int c = 1; c <= lastCol; c++)
            {
                var text = ws.Cell(OtSheetHeaderRow, c).GetString().Trim();
                if (text.Length == 0) continue;

                var m = OtCommentActualRegex.Match(text);
                if (!m.Success) continue;
                if (!string.Equals(m.Groups[1].Value, monthTag, StringComparison.OrdinalIgnoreCase)) continue;

                header = text;
                return c;
            }

            return 0;
        }

        /// The column holding this period's "Comment &lt;MON&gt; vs &lt;PREV&gt; revised" text, or 0
        /// when the sheet has none. Matched on the same header row as FindOtCommentColumn, and
        /// anchored on the first month tag so a sheet carrying several periods side by side
        /// still yields the one being imported.
        private static int FindOtCompareCommentColumn(IXLWorksheet ws, string monthTag, out string header)
        {
            header = string.Empty;
            var lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;

            for (int c = 1; c <= lastCol; c++)
            {
                var text = ws.Cell(OtSheetHeaderRow, c).GetString().Trim();
                if (text.Length == 0) continue;

                var m = OtCommentCompareRegex.Match(text);
                if (!m.Success) continue;
                if (!string.Equals(m.Groups[1].Value, monthTag, StringComparison.OrdinalIgnoreCase)) continue;

                header = text;
                return c;
            }

            return 0;
        }

        /// A comment written once across vertically merged rows belongs to every department it
        /// covers — the sheet does this when one explanation applies to several (e.g. FM and TP
        /// share "OT FM/TP/FI ปรับลดลง…"). Only the merge's anchor cell holds the text, so the
        /// rows underneath have to be redirected to it.
        private static string GetMergedAwareString(IXLWorksheet ws, int row, int col)
        {
            var cell = ws.Cell(row, col);
            if (cell.IsMerged())
            {
                var anchor = cell.MergedRange()?.FirstCell();
                if (anchor != null) return anchor.GetString().Trim();
            }
            return cell.GetString().Trim();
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

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    // ── Request ───────────────────────────────────────────────────────────────
    public class PdPlanParams
    {
        public int Year { get; set; }
        public int Month { get; set; }
    }

    // ── Response shape (mirrors reference_pdplan_data.json) ────────────────────
    public class PdPlanValues
    {
        public double? PlanOrg { get; set; }
        public double? Diff { get; set; }
        public double? DiffPct { get; set; }

        public double?[] W1 { get; set; } = { null, null, null };
        public double?[] W2 { get; set; } = { null, null, null };
        public double?[] W3 { get; set; } = { null, null, null };
        public double?[] W4 { get; set; } = { null, null, null };
        public double?[] M { get; set; } = { null, null, null };
    }

    public class PdPlanRow
    {
        public string Label { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string Kind { get; set; } = "data";   // data | sub | total | metric | spacer
        public string? Color { get; set; }             // null | "baht" | "ng"
        public int Indent { get; set; }
        public int R { get; set; }
        public PdPlanValues Values { get; set; } = new();
    }

    public class PdPlanSection
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public List<PdPlanRow> Rows { get; set; } = new();
    }

    public class PdPlanWeek
    {
        public string Key { get; set; } = string.Empty;   // "0".."3" | "m"
        public string Label { get; set; } = string.Empty;
        public string Range { get; set; } = string.Empty;
    }

    public class PdPlanResponse
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public string PeriodLabel { get; set; } = string.Empty;   // e.g. "Jun 2026"
        public string ActualsSyncedAt { get; set; } = string.Empty;
        public List<PdPlanWeek> Weeks { get; set; } = new();

        /// The four Accounting-defined week ranges — drives the date chips and prefills the
        /// "Set Weeks" modal. Unconfigured weeks come back with null dates and an empty Label.
        public List<BudgetWeekConfigDto> WeekConfigs { get; set; } = new();
        public List<PdPlanSection> Sections { get; set; } = new();
    }

    public partial class BudgetControlService
    {
        public async Task<PdPlanResponse> GetPdPlanAsync(PdPlanParams p)
        {
            var year = p.Year > 0 ? p.Year : DateTime.Now.Year;
            var month = p.Month is >= 1 and <= 12 ? p.Month : DateTime.Now.Month;

            var monthName = new DateTime(year, month, 1).ToString("MMM", CultureInfo.InvariantCulture);

            // Week ranges are Accounting-owned (the "Set Weeks" dialog) — a week that hasn't been
            // configured yet simply shows no date range, rather than a guessed 1–7 / 8–14 / … span.
            var weekConfigs = await GetBudgetWeekConfigsAsync(year, month);

            var weeks = weekConfigs
                .Select(c => new PdPlanWeek
                {
                    Key   = (c.WeekNo - 1).ToString(),   // "0".."3"
                    Label = $"Week {c.WeekNo}",
                    Range = c.Label
                })
                .ToList();

            weeks.Add(new PdPlanWeek { Key = "m", Label = "Month Total", Range = $"{monthName} {year}" });

            var dbCategories = await _s1context.MasBudgetCategory
                .Where(c => c.budget_category_isactive)
                .OrderBy(c => c.budget_category_displayorder)
                .ToListAsync();

            var dbItems = await _s1context.MasBudgetItem
                .Where(i => i.budget_item_isactive)
                .OrderBy(i => i.budget_category_id)
                .ThenBy(i => i.budget_item_displayorder)
                .ToListAsync();

            var response = new PdPlanResponse
            {
                Year = year,
                Month = month,
                PeriodLabel = $"{monthName} {year}",
                ActualsSyncedAt = DateTime.Now.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture),
                Weeks = weeks,
                WeekConfigs = weekConfigs,
                Sections = BuildMockSections(dbCategories, dbItems),
            };

            return response;
        }

        // Row shape (Unit/Kind/Color/Indent/R) stays hardcoded below — the display name is 100%
        // DB-driven (MasBudgetItem.budget_item_id is a stable reference, so renaming in the DB
        // shows up with no code change and no hardcoded text to keep in sync). Any active item
        // not referenced by id below (i.e. added after this code was written) is appended as a
        // plain data row at the end of its section — see the loop after `sections`.
        private static List<PdPlanSection> BuildMockSections(List<MasBudgetCategoryModel> categories, List<MasBudgetItemModel> items)
        {
            var c1 = categories.Count > 0 ? categories[0].budget_category_id : 1;
            var c2 = categories.Count > 1 ? categories[1].budget_category_id : 2;
            var c3 = categories.Count > 2 ? categories[2].budget_category_id : 3;
            var c4 = categories.Count > 3 ? categories[3].budget_category_id : 4;
            var c5 = categories.Count > 4 ? categories[4].budget_category_id : 5;
            var c6 = categories.Count > 5 ? categories[5].budget_category_id : 6;

            var itemsByCategory = items
                .GroupBy(i => i.budget_category_id)
                .ToDictionary(g => g.Key, g => g.OrderBy(i => i.budget_item_displayorder).ToList());

            var itemsById = items.ToDictionary(i => i.budget_item_id);
            var consumed = new HashSet<int>();

            // No fallback text: if itemId isn't found (item deactivated/deleted in DB), the row
            // just shows a blank Description — the name lives only in MasBudgetItem now.
            string Item(int itemId)
            {
                consumed.Add(itemId);
                return itemsById.TryGetValue(itemId, out var it) ? it.budget_item_name : "";
            }

            var sections = new List<PdPlanSection>
            {
                new PdPlanSection
                {
                    Id    = categories.Count > 0 ? categories[0].budget_category_name : "1. Sale Forecast",
                    Title = categories.Count > 0 ? categories[0].budget_category_name : "1. Sale Forecast",
                    Rows  = new()
                    {
                        new PdPlanRow { Label = Item(1), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 6, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 7, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Price/Pcs", Kind = "data", Color = null, Indent = 0, R = 8, Values = new() },
                        new PdPlanRow { Label = Item(2), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 9, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 10, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Price/Pcs", Kind = "data", Color = null, Indent = 0, R = 11, Values = new() },
                        new PdPlanRow { Label = Item(3), Unit = "Pcs", Kind = "total", Color = null, Indent = 0, R = 12, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 13, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Price/Pcs", Kind = "data", Color = null, Indent = 0, R = 14, Values = new() },
                    }
                },
                new PdPlanSection
                {
                    Id    = categories.Count > 1 ? categories[1].budget_category_name : "2. Purchase FG",
                    Title = categories.Count > 1 ? categories[1].budget_category_name : "2. Purchase FG",
                    Rows  = new()
                    {
                        new PdPlanRow { Label = Item(4), Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 17, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 18, Values = new() },
                        new PdPlanRow { Label = Item(5), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 19, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Cost/Pcs", Kind = "data", Color = null, Indent = 0, R = 20, Values = new() },
                        new PdPlanRow { Label = "", Unit = "% Cost per unit/Price (TD)", Kind = "data", Color = null, Indent = 0, R = 21, Values = new() },
                        new PdPlanRow { Label = "", Unit = "% Pur TD/Sale TD", Kind = "data", Color = null, Indent = 0, R = 22, Values = new() },
                    }
                },
                new PdPlanSection
                {
                    Id    = categories.Count > 2 ? categories[2].budget_category_name : "3. PD Plan",
                    Title = categories.Count > 2 ? categories[2].budget_category_name : "3. PD Plan",
                    Rows  = new()
                    {
                        new PdPlanRow { Label = Item(6), Unit = "", Kind = "sub", Color = null, Indent = 0, R = 25, Values = new() },
                        new PdPlanRow { Label = Item(7), Unit = "Kgs", Kind = "data", Color = null, Indent = 0, R = 26, Values = new() },
                        new PdPlanRow { Label = Item(8), Unit = "Kgs", Kind = "data", Color = null, Indent = 0, R = 27, Values = new() },
                        new PdPlanRow { Label = Item(9), Unit = "Kgs", Kind = "data", Color = null, Indent = 0, R = 28, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 29, Values = new() },
                        new PdPlanRow { Label = Item(10), Unit = "Pcs", Kind = "data", Color = "ng", Indent = 0, R = 30, Values = new() },
                        new PdPlanRow { Label = "", Unit = "%NG", Kind = "data", Color = "ng", Indent = 0, R = 31, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 32, Values = new() },
                        
                        new PdPlanRow { Label = Item(11), Unit = "", Kind = "sub", Color = null, Indent = 0, R = -33, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Kgs", Kind = "data", Color = null, Indent = 0, R = 33, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 34, Values = new() },
                        new PdPlanRow { Label = Item(12), Unit = "Pcs", Kind = "data", Color = "ng", Indent = 0, R = 35, Values = new() },
                        new PdPlanRow { Label = "", Unit = "%NG", Kind = "data", Color = "ng", Indent = 0, R = 36, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 37, Values = new() },
                        
                        new PdPlanRow { Label = Item(13), Unit = "", Kind = "sub", Color = null, Indent = 0, R = -38, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 38, Values = new() },
                        new PdPlanRow { Label = Item(14), Unit = "Pcs", Kind = "data", Color = "ng", Indent = 0, R = 39, Values = new() },
                        new PdPlanRow { Label = "", Unit = "%NG", Kind = "data", Color = "ng", Indent = 0, R = 40, Values = new() },
                        
                        new PdPlanRow { Label = Item(15), Unit = "", Kind = "sub", Color = null, Indent = 0, R = -41, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 41, Values = new() },
                        new PdPlanRow { Label = Item(16), Unit = "Pcs", Kind = "data", Color = "ng", Indent = 0, R = 42, Values = new() },
                        new PdPlanRow { Label = "", Unit = "%NG", Kind = "data", Color = "ng", Indent = 0, R = 43, Values = new() },
                        
                        new PdPlanRow { Label = Item(17), Unit = "", Kind = "sub", Color = null, Indent = 0, R = -44, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 44, Values = new() },
                        new PdPlanRow { Label = Item(18), Unit = "Pcs", Kind = "data", Color = "ng", Indent = 0, R = 45, Values = new() },
                        new PdPlanRow { Label = "", Unit = "%NG", Kind = "data", Color = "ng", Indent = 0, R = 46, Values = new() },
                        
                        new PdPlanRow { Label = Item(19), Unit = "Pcs", Kind = "sub", Color = "ng", Indent = 0, R = -47, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 47, Values = new() },
                        new PdPlanRow { Label = Item(20), Unit = "Pcs", Kind = "data", Color = "ng", Indent = 0, R = 48, Values = new() },
                        new PdPlanRow { Label = "", Unit = "% NG Rework", Kind = "data", Color = null, Indent = 0, R = 49, Values = new() },
                        
                        new PdPlanRow { Label = Item(21), Unit = "Pcs", Kind = "sub", Color = null, Indent = 0, R = -50, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 50, Values = new() },
                        new PdPlanRow { Label = Item(22), Unit = "Pcs", Kind = "data", Color = "ng", Indent = 0, R = 51, Values = new() },
                        new PdPlanRow { Label = "", Unit = "% NG", Kind = "data", Color = null, Indent = 0, R = 52, Values = new() },
                        
                        new PdPlanRow { Label = Item(23), Unit = "Pcs", Kind = "data", Color = "ng", Indent = 0, R = 53, Values = new() },
                        new PdPlanRow { Label = "", Unit = "% NG per FM", Kind = "data", Color = null, Indent = 0, R = 54, Values = new() },
                        new PdPlanRow { Label = Item(24), Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 55, Values = new() },
                        new PdPlanRow { Label = Item(25), Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 56, Values = new() },
                        new PdPlanRow { Label = Item(26), Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 57, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 58, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Cost/Pcs", Kind = "data", Color = null, Indent = 0, R = 59, Values = new() },
                        new PdPlanRow { Label = "", Unit = "% Cost per unit/Price (FM)", Kind = "data", Color = null, Indent = 0, R = 60, Values = new() },
                        new PdPlanRow { Label = Item(27), Unit = "Pcs", Kind = "total", Color = null, Indent = 0, R = 61, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 62, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Cost/Pcs", Kind = "data", Color = null, Indent = 0, R = 63, Values = new() },
                        new PdPlanRow { Label = Item(28), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 64, Values = new() },
                    }
                },
                new PdPlanSection
                {
                    Id    = categories.Count > 3 ? categories[3].budget_category_name : "4.  Materials",
                    Title = categories.Count > 3 ? categories[3].budget_category_name : "4.  Materials",
                    Rows  = new()
                    {
                        new PdPlanRow { Label = Item(29), Unit = "Kgs", Kind = "data", Color = null, Indent = 1, R = 67, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 68, Values = new() },
                        new PdPlanRow { Label = Item(30), Unit = "Kgs", Kind = "data", Color = null, Indent = 1, R = 69, Values = new() },
                        new PdPlanRow { Label = Item(31), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 70, Values = new() },
                        new PdPlanRow { Label = Item(30), Unit = "Kgs", Kind = "data", Color = null, Indent = 1, R = 71, Values = new() },
                        new PdPlanRow { Label = Item(32), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 72, Values = new() },
                        new PdPlanRow { Label = Item(33), Unit = "Kgs", Kind = "data", Color = null, Indent = 1, R = 73, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 74, Values = new() },
                        new PdPlanRow { Label = Item(34), Unit = "Kgs", Kind = "data", Color = null, Indent = 1, R = 75, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 76, Values = new() },
                        new PdPlanRow { Label = Item(35), Unit = "Kgs", Kind = "data", Color = null, Indent = 1, R = 77, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 78, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Cost/Kgs", Kind = "data", Color = null, Indent = 0, R = 79, Values = new() },
                        new PdPlanRow { Label = Item(36), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 80, Values = new() },
                        
                        new PdPlanRow { Kind = "spacer", R = 81, Values = new() },
                        
                        new PdPlanRow { Label = Item(37), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 82, Values = new() },
                        new PdPlanRow { Label = Item(38), Unit = "Kgs", Kind = "data", Color = null, Indent = 0, R = 83, Values = new() },
                        new PdPlanRow { Label = Item(39), Unit = "Baht", Kind = "metric", Color = "baht", Indent = 0, R = 84, Values = new() },
                        new PdPlanRow { Label = Item(40), Unit = "Kgs", Kind = "data", Color = null, Indent = 0, R = 85, Values = new() },
                        new PdPlanRow { Label = Item(41), Unit = "Baht", Kind = "metric", Color = "baht", Indent = 0, R = 86, Values = new() },
                        new PdPlanRow { Label = Item(42), Unit = "Kgs", Kind = "data", Color = null, Indent = 0, R = 87, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 88, Values = new() },
                        new PdPlanRow { Label = Item(43), Unit = "Kgs", Kind = "total", Color = null, Indent = 0, R = 89, Values = new() },
                        new PdPlanRow { Label = Item(44), Unit = "Baht", Kind = "metric", Color = "baht", Indent = 0, R = 90, Values = new() },
                        new PdPlanRow { Label = Item(45), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 91, Values = new() },
                        
                        new PdPlanRow { Kind = "spacer", R = 92, Values = new() },
                        
                        new PdPlanRow { Label = Item(46), Unit = "", Kind = "sub", Color = null, Indent = 0, R = 93, Values = new() },
                        
                        new PdPlanRow { Kind = "spacer", R = 94, Values = new() },
                        
                        new PdPlanRow { Label = Item(47), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 95, Values = new() },
                        new PdPlanRow { Label = Item(48), Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 96, Values = new() },
                        new PdPlanRow { Label = Item(49), Unit = "Pcs", Kind = "data", Color = null, Indent = 0, R = 97, Values = new() },
                        new PdPlanRow { Label = Item(50), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 98, Values = new() },
                        new PdPlanRow { Label = Item(51), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 99, Values = new() },
                        new PdPlanRow { Label = Item(52), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 100, Values = new() },
                        new PdPlanRow { Label = Item(53), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 101, Values = new() },
                        new PdPlanRow { Label = Item(54), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 102, Values = new() },
                        
                        new PdPlanRow { Kind = "spacer", R = 103, Values = new() },
                        
                        new PdPlanRow { Label = Item(55), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 104, Values = new() },
                        new PdPlanRow { Label = Item(56), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 105, Values = new() },
                        
                        new PdPlanRow { Kind = "spacer", R = 106, Values = new() },
                        
                        new PdPlanRow { Label = Item(57), Unit = "", Kind = "sub", Color = null, Indent = 0, R = 107, Values = new() },
                        new PdPlanRow { Label = Item(58), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 108, Values = new() },
                        new PdPlanRow { Label = Item(59), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 109, Values = new() },
                        new PdPlanRow { Label = Item(60), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 110, Values = new() },
                        new PdPlanRow { Label = Item(61), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 111, Values = new() },
                        new PdPlanRow { Label = Item(62), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 112, Values = new() },
                        new PdPlanRow { Label = Item(63), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 113, Values = new() },
                        new PdPlanRow { Label = Item(64), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 114, Values = new() },
                        
                        new PdPlanRow { Kind = "spacer", R = 1145, Values = new() },
                        
                        new PdPlanRow { Label = Item(65), Unit = "Pcs", Kind = "metric", Color = "ng", Indent = 0, R = 115, Values = new() },
                        new PdPlanRow { Label = Item(66), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 116, Values = new() },
                        new PdPlanRow { Label = Item(67), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 117, Values = new() },
                        new PdPlanRow { Label = Item(68), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 118, Values = new() },
                        new PdPlanRow { Label = Item(69), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 119, Values = new() },
                        new PdPlanRow { Label = Item(70), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 120, Values = new() },
                        new PdPlanRow { Label = Item(71), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 121, Values = new() },
                    }
                },
                new PdPlanSection
                {
                    Id    = categories.Count > 4 ? categories[4].budget_category_name : "5. Factory expenses",
                    Title = categories.Count > 4 ? categories[4].budget_category_name : "5. Factory expenses",
                    Rows  = new()
                    {
                        new PdPlanRow { Label = Item(72), Unit = "", Kind = "sub", Color = null, Indent = 0, R = 124, Values = new() },
                        new PdPlanRow { Label = Item(73), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 125, Values = new() },
                        new PdPlanRow { Label = Item(74), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 126, Values = new() },
                        new PdPlanRow { Label = Item(75), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 127, Values = new() },
                        new PdPlanRow { Label = Item(76), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 128, Values = new() },
                        new PdPlanRow { Label = Item(77), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 129, Values = new() },
                        new PdPlanRow { Label = Item(78), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 130, Values = new() },
                        new PdPlanRow { Label = Item(79), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 131, Values = new() },
                        new PdPlanRow { Label = Item(80), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 132, Values = new() },
                        new PdPlanRow { Label = Item(81), Unit = "", Kind = "total", Color = null, Indent = 0, R = 133, Values = new() },
                        new PdPlanRow { Label = Item(82), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 134, Values = new() },
                        new PdPlanRow { Label = Item(83), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 135, Values = new() },
                        
                        new PdPlanRow { Kind = "spacer", R = 136, Values = new() },
                        
                        new PdPlanRow { Label = Item(84), Unit = "", Kind = "sub", Color = null, Indent = 0, R = 137, Values = new() },
                        new PdPlanRow { Label = Item(85), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 138, Values = new() },
                        new PdPlanRow { Label = Item(86), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 139, Values = new() },
                        new PdPlanRow { Label = Item(87), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 140, Values = new() },
                        new PdPlanRow { Label = Item(88), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 141, Values = new() },
                        new PdPlanRow { Label = Item(89), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 142, Values = new() },
                        new PdPlanRow { Label = Item(90), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 143, Values = new() },
                        new PdPlanRow { Label = Item(91), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 144, Values = new() },
                        new PdPlanRow { Label = Item(92), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 145, Values = new() },
                        new PdPlanRow { Label = Item(93), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 146, Values = new() },
                        new PdPlanRow { Label = Item(81), Unit = "", Kind = "total", Color = null, Indent = 0, R = 147, Values = new() },
                        new PdPlanRow { Label = Item(82), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 148, Values = new() },
                        new PdPlanRow { Label = Item(83), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 149, Values = new() },
                        
                        new PdPlanRow { Kind = "spacer", R = 150, Values = new() },
                        
                        new PdPlanRow { Label = Item(81), Unit = "", Kind = "total", Color = null, Indent = 0, R = 151, Values = new() },
                        new PdPlanRow { Label = Item(82), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 152, Values = new() },
                        new PdPlanRow { Label = Item(83), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 153, Values = new() },
                        
                        new PdPlanRow { Kind = "spacer", R = 154, Values = new() },
                        
                        new PdPlanRow { Label = Item(94), Unit = "", Kind = "sub", Color = null, Indent = 0, R = 155, Values = new() },
                        new PdPlanRow { Label = Item(95), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 156, Values = new() },
                        new PdPlanRow { Label = Item(96), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 157, Values = new() },
                        new PdPlanRow { Label = Item(89), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 158, Values = new() },
                        new PdPlanRow { Label = Item(97), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 159, Values = new() },
                        new PdPlanRow { Label = Item(92), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 160, Values = new() },
                        new PdPlanRow { Label = Item(93), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 161, Values = new() },
                        new PdPlanRow { Label = Item(81), Unit = "", Kind = "total", Color = null, Indent = 0, R = 162, Values = new() },
                        new PdPlanRow { Label = Item(98), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 163, Values = new() },
                    }
                },
                new PdPlanSection
                {
                    Id    = categories.Count > 5 ? categories[5].budget_category_name : "6) Stock Tool",
                    Title = categories.Count > 5 ? categories[5].budget_category_name : "6) Stock Tool",
                    Rows  = new()
                    {
                        new PdPlanRow { Label = Item(99), Unit = "", Kind = "sub", Color = null, Indent = 0, R = 167, Values = new() },
                        new PdPlanRow { Label = Item(100), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 168, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 169, Values = new() },
                        new PdPlanRow { Label = Item(101), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 170, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 171, Values = new() },
                        new PdPlanRow { Label = Item(102), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 172, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 173, Values = new() },
                        new PdPlanRow { Label = Item(103), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 174, Values = new() },
                        new PdPlanRow { Label = Item(104), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 175, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 176, Values = new() },
                        new PdPlanRow { Label = Item(105), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 177, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 178, Values = new() },
                        
                        new PdPlanRow { Label = Item(106), Unit = "", Kind = "sub", Color = null, Indent = 0, R = 180, Values = new() },
                        new PdPlanRow { Label = Item(100), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 181, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 182, Values = new() },
                        new PdPlanRow { Label = Item(101), Unit = "Pcs", Kind = "metric", Color = null, Indent = 0, R = 183, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 184, Values = new() },
                        new PdPlanRow { Label = Item(102), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 185, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 186, Values = new() },
                        new PdPlanRow { Label = Item(103), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 187, Values = new() },
                        new PdPlanRow { Label = Item(104), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 188, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 189, Values = new() },
                        new PdPlanRow { Label = Item(105), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 190, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 191, Values = new() },
                        
                        new PdPlanRow { Label = Item(107), Unit = "", Kind = "sub", Color = null, Indent = 0, R = 193, Values = new() },
                        new PdPlanRow { Label = Item(100), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 194, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 195, Values = new() },
                        new PdPlanRow { Label = Item(108), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 196, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 197, Values = new() },
                        new PdPlanRow { Label = Item(104), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 198, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 199, Values = new() },
                        new PdPlanRow { Label = Item(109), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 200, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 201, Values = new() },
                        
                        new PdPlanRow { Label = Item(110), Unit = "", Kind = "sub", Color = null, Indent = 0, R = 204, Values = new() },
                        new PdPlanRow { Label = Item(100), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 205, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 206, Values = new() },
                        new PdPlanRow { Label = Item(111), Unit = "", Kind = "metric", Color = null, Indent = 0, R = 207, Values = new() },
                        new PdPlanRow { Label = Item(102), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 209, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 210, Values = new() },
                        new PdPlanRow { Label = Item(112), Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 211, Values = new() },
                        new PdPlanRow { Label = Item(104), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 212, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 213, Values = new() },
                        new PdPlanRow { Label = Item(113), Unit = "Pcs", Kind = "data", Color = null, Indent = 1, R = 214, Values = new() },
                        new PdPlanRow { Label = "", Unit = "Baht", Kind = "data", Color = "baht", Indent = 0, R = 215, Values = new() },
                    }
                }
            };

            // Support dynamically added categories from database (To Do requirement)
            var sectionCategoryIds = new List<int> { c1, c2, c3, c4, c5, c6 };
            if (categories.Count > 6)
            {
                for (int i = 6; i < categories.Count; i++)
                {
                    sections.Add(new PdPlanSection
                    {
                        Id = categories[i].budget_category_name,
                        Title = categories[i].budget_category_name,
                        Rows = new()
                    });
                    sectionCategoryIds.Add(categories[i].budget_category_id);
                }
            }

            // Any active MasBudgetItem not matched above (added after this skeleton was written)
            // gets appended as a plain data row at the end of its section — no code change needed
            // to show a brand-new item, only Unit/Kind/Color/Indent for it would still need coding.
            var nextR = 9000;
            for (int i = 0; i < sections.Count && i < sectionCategoryIds.Count; i++)
            {
                if (!itemsByCategory.TryGetValue(sectionCategoryIds[i], out var catItems)) continue;
                foreach (var leftover in catItems.Where(x => !consumed.Contains(x.budget_item_id)))
                {
                    sections[i].Rows.Add(new PdPlanRow
                    {
                        Label = leftover.budget_item_name,
                        Unit = "",
                        Kind = "data",
                        Color = null,
                        Indent = 0,
                        R = nextR++,
                        Values = new()
                    });
                }
            }

            return sections;
        }
    }
}

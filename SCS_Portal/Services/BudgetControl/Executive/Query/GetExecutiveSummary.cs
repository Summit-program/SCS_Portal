using SCS_Portal.Services.BudgetControl.PdPlan;
using System.Globalization;
using System.Text.Json.Serialization;

namespace SCS_Portal.Services.BudgetControl.Executive
{
    // ── Request ───────────────────────────────────────────────────────────────
    public class ExecutiveSummaryParams
    {
        public int Year { get; set; }
        public int Month { get; set; }

        /// Comparison period. Null (or out of range) falls back to the month
        /// immediately before Year/Month.
        public int? CompareYear { get; set; }
        public int? CompareMonth { get; set; }
    }

    // ── Response shapes ──────────────────────────────────────────────────────
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum ExecStatus { Good, Watch, Alert, Data, Flat }

    public class ExecKpiCard
    {
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public double? Value { get; set; }
        public double? PlanValue { get; set; }
        public double? AchievementPct { get; set; }
        public double? MomPct { get; set; }
        public double? PrevValue { get; set; }
        public bool Highlight { get; set; }

        /// plan — sub-line reads against Plan ("Plan 557,000 · 90.5%")
        /// mom  — sub-line reads against the comparison month ("May 21.7M · −1.6%")
        public string SubKind { get; set; } = "plan";
        public ExecStatus Status { get; set; }
    }

    public class ExecBarColumn
    {
        public string Label { get; set; } = string.Empty;
        /// plan-prev | actual-prev | plan-cur | actual-cur — drives the bar's shade.
        public string Tone { get; set; } = "plan-prev";
        public double? Value { get; set; }
    }

    public class ExecBarGroup
    {
        public string Label { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public bool IsNg { get; set; }
        /// The coloured caption under a group — "mom" reads as a ▲/▼ trend,
        /// "ach" as a "% of plan" achievement. Null Pct hides the caption.
        public string DeltaKind { get; set; } = "mom";
        public double? DeltaPct { get; set; }
        public ExecStatus DeltaStatus { get; set; }
        public List<ExecBarColumn> Columns { get; set; } = new();
    }

    public class ExecTableRow
    {
        public string Item { get; set; } = string.Empty;
        public double? PrevPlan { get; set; }
        public double? PrevActual { get; set; }
        public double? CurPlan { get; set; }
        public double? CurActual { get; set; }
        public double? AchPct { get; set; }
        public double? MomPct { get; set; }
        public ExecStatus Status { get; set; }

        /// AchPct's own grade against Plan. Rows whose headline verdict is a MoM move (§4
        /// Tool, §5) carry a Status that says nothing about plan achievement, so the Ach.
        /// readout must not borrow it — doing so let a MoM-driven Alert print "over plan".
        public ExecStatus AchStatus { get; set; }

        /// The comparison month's own achievement (prev Actual ÷ prev Plan), graded the same
        /// way as AchPct/Status. There is no prev-month MoM: that would need a third period
        /// load, so the tables render its slot as a dash.
        public double? PrevAchPct { get; set; }
        public ExecStatus PrevStatus { get; set; }
    }

    public class ExecNgTargetWidget
    {
        public double? PrevPct { get; set; }
        public double? CurPct { get; set; }
        public double? TargetPct { get; set; }
        public double ScaleMax { get; set; } = 5.0;
    }

    public class ExecSection
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;

        /// columns — bar groups side by side, no card border
        /// panels  — same, each group in its own bordered card (§1, §2)
        /// boxes   — each group in its own bordered panel with a delta caption (§4)
        /// grouped — every group's bar pair inside one panel on a shared scale (§5)
        public string BarLayout { get; set; } = "columns";
        public string BarPanelTitle { get; set; } = string.Empty;

        /// full      — prev Plan/Actual + Ach(prev) + cur Plan/Actual + Ach(cur) (§1, §2)
        /// achMom    — same columns, each month's readout headed "Ach. / MoM" (§3)
        /// toolPlate — same as achMom, cur readout headed "MoM / Ach." (§4)
        /// mom       — prev Actual + cur Actual + MoM (§5)
        public string TableVariant { get; set; } = "full";

        public List<ExecKpiCard> StatCards { get; set; } = new();
        public List<ExecBarGroup> BarGroups { get; set; } = new();
        public ExecNgTargetWidget? NgTarget { get; set; }
        public List<ExecTableRow> Rows { get; set; } = new();
    }

    public class ExecutiveSummaryResponse
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public int CompareYear { get; set; }
        public int CompareMonth { get; set; }
        public string PeriodLabel { get; set; } = string.Empty;      // "Jun 2026"
        public string PrevPeriodLabel { get; set; } = string.Empty;  // "May 2026"
        public string PeriodShort { get; set; } = string.Empty;      // "Jun"
        public string PrevPeriodShort { get; set; } = string.Empty;  // "May"
        public string DataSourceLabel { get; set; } = string.Empty;
        public List<ExecKpiCard> Kpis { get; set; } = new();
        public ExecSection Section1 { get; set; } = new();
        public ExecSection Section2 { get; set; } = new();
        public ExecSection Section3 { get; set; } = new();
        public ExecSection Section4 { get; set; } = new();
        public ExecSection Section5 { get; set; } = new();
    }

    public partial class ExecutiveSummaryService
    {
        // R constants — the PD Plan worksheet's stable per-row key (see GetPdPlan.cs).
        // Verified against the live MasBudgetItem.budget_item_rows JSON, not the
        // 2026-07-10 seed file (whose displayorder/name text has since drifted).
        private static class ExecRow
        {
            public const int SalesPcs = 12, SalesBaht = 13;                       // Category 1 "Total"
            public const int ProdKgs = 28, ProdPcs = 29;                          // Category 3 "Total used (Good+Setup)"
            public const int NgPcs = 53;                                         // Category 3 "Total NG (FM&TP&FI&Other)"
            // Category 4 "Add: Purchase in Month PD". The Baht side was re-created as r3001 and
            // the item behind the old r70 ("PD") is inactive, so reading 70 returned nothing.
            // The Engineer purchase pair (old r71 Kgs / r72 Baht) is gone from the worksheet
            // entirely — both items inactive — so Purchase is now the PD lines alone. A summed
            // Actual is strict about missing parts, and those two dead rows were nulling the
            // whole Purchase total even though PD itself had figures.
            public const int PurchaseKgsPd = 69, PurchaseBahtPd = 3001;
            public const int StockRmKgs = 77, StockRmBaht = 78;                   // Category 4 "Ending materials"
            public const int EndingInvPcs = 101;                                 // Category 4 "Ending Inventory (ERP)"
            // Stock detail. PD Plan only carries these in Pcs — swap the constant and the
            // card's Unit together if a Baht row is added later.
            public const int StockWipPcs = 114, StockFgPcs = 120;                // Category 4 "Total WIP" / "Total FG"
            // Category 5 5.1 Tool block. Of the three Tool lines only "Tool Used" is live:
            // "Tool used PD - Adjustment" (r126) and "Tool Supply/Tool Accessory" (r127) both have
            // an inactive item, so PD Plan never emits them and reading either returned nothing —
            // which nulled the whole Tool Actual, since a summed Actual is strict about missing
            // parts. "Tool Used" carries the Tool figure on its own: its Actual resolves from the
            // four GL codes mapped to it (51001/51002/51003/51008), not from a typed-in amount.
            public const int ToolUsed = 125;
            public const int PlateService = 131;                                 // Category 5 "Plate service"
            public const int DirectLabor = 138, IndirectLabor = 140;             // Category 5 5.2
            public const int DirectLaborOt = 139, IndirectLaborOt = 141;         // Category 5 5.2
            public const int BonusEbo = 142, OtherExpenses5_2 = 146;             // Category 5 5.2
            public const int SalaryWelfare = 156, SaleAdminOt = 157, Transportation = 159; // Category 5 5.3
        }

        private enum ExecDirection { HigherIsBetter, LowerIsBetter, Neutral }

        public async Task<ExecutiveSummaryResponse> GetExecutiveSummaryAsync(ExecutiveSummaryParams p, string employeeId)
        {
            var year = p.Year > 0 ? p.Year : DateTime.Now.Year;
            var month = p.Month is >= 1 and <= 12 ? p.Month : DateTime.Now.Month;
            var prevDate = (p.CompareYear is > 0 && p.CompareMonth is >= 1 and <= 12)
                ? new DateTime(p.CompareYear.Value, p.CompareMonth.Value, 1)
                : new DateTime(year, month, 1).AddMonths(-1);

            var curShort = new DateTime(year, month, 1).ToString("MMM", CultureInfo.InvariantCulture);
            // A freely chosen comparison period can land in another year, where a bare
            // "Jun" bar label would be indistinguishable from the current "Jun".
            var prevShort = prevDate.Year == year
                ? prevDate.ToString("MMM", CultureInfo.InvariantCulture)
                : prevDate.ToString("MMM yy", CultureInfo.InvariantCulture);

            // "MMM yyyy" — matches PdPlanResponse.PeriodLabel, which the summary used to read
            // off the two full GetPdPlanAsync builds it no longer makes.
            var curLabel = new DateTime(year, month, 1).ToString("MMM yyyy", CultureInfo.InvariantCulture);
            var prevLabel = prevDate.ToString("MMM yyyy", CultureInfo.InvariantCulture);

            // Value source — see BuildExecValuesByRAsync. Reads the same worksheet PD Plan
            // renders, derived cells included, so every figure below matches what a user sees
            // in that page's Month Total column.
            var curByR = await BuildExecValuesByRAsync(year, month, employeeId);
            var prevByR = await BuildExecValuesByRAsync(prevDate.Year, prevDate.Month, employeeId);

            double? CurPlan(int r) => Val(curByR, r, 0);
            double? CurActual(int r) => Val(curByR, r, 1);
            double? PrevPlan(int r) => Val(prevByR, r, 0);
            double? PrevActual(int r) => Val(prevByR, r, 1);

            var response = new ExecutiveSummaryResponse
            {
                Year = year,
                Month = month,
                CompareYear = prevDate.Year,
                CompareMonth = prevDate.Month,
                PeriodLabel = curLabel,
                PrevPeriodLabel = prevLabel,
                PeriodShort = curShort,
                PrevPeriodShort = prevShort,
                DataSourceLabel = $"PD Plan — {curLabel} Budget plan & actual · Comparing {prevLabel} vs {curLabel}",
            };

            // ── Section 1 — Total Sales ─────────────────────────────────────────
            response.Section1 = new ExecSection
            {
                Id = "sales",
                Title = "Total Sales",
                Subtitle = "Total Sales · Pcs & Baht",
                BarLayout = "panels",
                TableVariant = "full",
                BarGroups = new()
                {
                    QuadBars("Sales (Pcs)", "Pcs", prevShort, curShort, false,
                        PrevPlan(ExecRow.SalesPcs), PrevActual(ExecRow.SalesPcs), CurPlan(ExecRow.SalesPcs), CurActual(ExecRow.SalesPcs)),
                    QuadBars("Sales (Baht)", "Baht", prevShort, curShort, false,
                        PrevPlan(ExecRow.SalesBaht), PrevActual(ExecRow.SalesBaht), CurPlan(ExecRow.SalesBaht), CurActual(ExecRow.SalesBaht)),
                },
                Rows = new()
                {
                    BuildRow("Sales (Pcs)", PrevPlan(ExecRow.SalesPcs), PrevActual(ExecRow.SalesPcs), CurPlan(ExecRow.SalesPcs), CurActual(ExecRow.SalesPcs), ExecDirection.HigherIsBetter),
                    BuildRow("Sales (Baht)", PrevPlan(ExecRow.SalesBaht), PrevActual(ExecRow.SalesBaht), CurPlan(ExecRow.SalesBaht), CurActual(ExecRow.SalesBaht), ExecDirection.HigherIsBetter),
                },
            };

            // ── Section 2 — FM Production & Defects ─────────────────────────────
            var prevNgPctPlan = Ratio(PrevPlan(ExecRow.NgPcs), PrevPlan(ExecRow.ProdPcs));
            var prevNgPctActual = Ratio(PrevActual(ExecRow.NgPcs), PrevActual(ExecRow.ProdPcs));
            var curNgPctPlan = Ratio(CurPlan(ExecRow.NgPcs), CurPlan(ExecRow.ProdPcs));
            var curNgPctActual = Ratio(CurActual(ExecRow.NgPcs), CurActual(ExecRow.ProdPcs));
            var ngPctAch = AchPct(curNgPctActual, curNgPctPlan);
            var ngPctPrevAch = AchPct(prevNgPctActual, prevNgPctPlan);

            response.Section2 = new ExecSection
            {
                Id = "production",
                Title = "FM Production & Defects",
                Subtitle = "Total used (Good+Setup) · Total NG (FM&TP&FI&Other)",
                BarLayout = "panels",
                TableVariant = "full",
                BarGroups = new()
                {
                    QuadBars("Production (Kgs)", "Kgs", prevShort, curShort, false, PrevPlan(ExecRow.ProdKgs), PrevActual(ExecRow.ProdKgs), CurPlan(ExecRow.ProdKgs), CurActual(ExecRow.ProdKgs)),
                    QuadBars("Production (Pcs)", "Pcs", prevShort, curShort, false, PrevPlan(ExecRow.ProdPcs), PrevActual(ExecRow.ProdPcs), CurPlan(ExecRow.ProdPcs), CurActual(ExecRow.ProdPcs)),
                    QuadBars("Total NG (Pcs)", "Pcs", prevShort, curShort, true, PrevPlan(ExecRow.NgPcs), PrevActual(ExecRow.NgPcs), CurPlan(ExecRow.NgPcs), CurActual(ExecRow.NgPcs)),
                },
                NgTarget = new ExecNgTargetWidget
                {
                    PrevPct = prevNgPctActual,
                    CurPct = curNgPctActual,
                    TargetPct = curNgPctPlan,
                    ScaleMax = 5.0,
                },
                Rows = new()
                {
                    BuildRow("Total used (Kgs)", PrevPlan(ExecRow.ProdKgs), PrevActual(ExecRow.ProdKgs), CurPlan(ExecRow.ProdKgs), CurActual(ExecRow.ProdKgs), ExecDirection.HigherIsBetter),
                    BuildRow("Total used (Pcs)", PrevPlan(ExecRow.ProdPcs), PrevActual(ExecRow.ProdPcs), CurPlan(ExecRow.ProdPcs), CurActual(ExecRow.ProdPcs), ExecDirection.HigherIsBetter),
                    BuildRow("Total NG (Pcs)", PrevPlan(ExecRow.NgPcs), PrevActual(ExecRow.NgPcs), CurPlan(ExecRow.NgPcs), CurActual(ExecRow.NgPcs), ExecDirection.LowerIsBetter),
                    new ExecTableRow
                    {
                        Item = "%NG per FM",
                        PrevPlan = prevNgPctPlan,
                        PrevActual = prevNgPctActual,
                        CurPlan = curNgPctPlan,
                        CurActual = curNgPctActual,
                        AchPct = ngPctAch,
                        MomPct = MomPct(curNgPctActual, prevNgPctActual),
                        Status = Classify(ngPctAch, ExecDirection.LowerIsBetter),
                        AchStatus = Classify(ngPctAch, ExecDirection.LowerIsBetter),
                        PrevAchPct = ngPctPrevAch,
                        PrevStatus = Classify(ngPctPrevAch, ExecDirection.LowerIsBetter),
                    },
                },
            };

            // ── Section 3 — Materials & Stock ───────────────────────────────────
            // Purchase is a single pair of rows now (see ExecRow.PurchaseKgsPd), so there is
            // nothing left to sum — the values are read straight off the PD lines.
            var purchaseKgsCurP = CurPlan(ExecRow.PurchaseKgsPd);
            var purchaseKgsCurA = CurActual(ExecRow.PurchaseKgsPd);
            var purchaseKgsPrevP = PrevPlan(ExecRow.PurchaseKgsPd);
            var purchaseKgsPrevA = PrevActual(ExecRow.PurchaseKgsPd);

            var purchaseBahtCurP = CurPlan(ExecRow.PurchaseBahtPd);
            var purchaseBahtCurA = CurActual(ExecRow.PurchaseBahtPd);
            var purchaseBahtPrevP = PrevPlan(ExecRow.PurchaseBahtPd);
            var purchaseBahtPrevA = PrevActual(ExecRow.PurchaseBahtPd);

            response.Section3 = new ExecSection
            {
                Id = "materials",
                Title = "Materials & Stock",
                Subtitle = "Purchase · Stock RM · Ending Inventory (ERP) · WIP / FG",
                BarLayout = "none",
                TableVariant = "full",
                StatCards = new()
                {
                    StatCard("Purchase in Month (Kgs)", "Kgs", purchaseKgsCurA, purchaseKgsCurP, false),
                    StatCard("Purchase in Month (Baht)", "Baht", purchaseBahtCurA, purchaseBahtCurP, false),
                    StatCard("Stock RM Ending (Kgs)", "Kgs", CurActual(ExecRow.StockRmKgs), CurPlan(ExecRow.StockRmKgs), false),
                    StatCard("Stock RM Ending (Baht)", "Baht", CurActual(ExecRow.StockRmBaht), CurPlan(ExecRow.StockRmBaht), false),
                    StatCard("Ending Inventory (ERP) — Total Stock", "Pcs", CurActual(ExecRow.EndingInvPcs), CurPlan(ExecRow.EndingInvPcs), true),
                    MomStatCard("Stock WIP (Pcs)", "Pcs", CurActual(ExecRow.StockWipPcs), PrevActual(ExecRow.StockWipPcs)),
                    MomStatCard("Stock FG (Pcs)", "Pcs", CurActual(ExecRow.StockFgPcs), PrevActual(ExecRow.StockFgPcs)),
                },
                Rows = new()
                {
                    BuildRow("Purchase (Kgs)", purchaseKgsPrevP, purchaseKgsPrevA, purchaseKgsCurP, purchaseKgsCurA, ExecDirection.LowerIsBetter),
                    BuildRow("Purchase (Baht)", purchaseBahtPrevP, purchaseBahtPrevA, purchaseBahtCurP, purchaseBahtCurA, ExecDirection.LowerIsBetter),
                    BuildRow("Stock RM Ending (Kgs)", PrevPlan(ExecRow.StockRmKgs), PrevActual(ExecRow.StockRmKgs), CurPlan(ExecRow.StockRmKgs), CurActual(ExecRow.StockRmKgs), ExecDirection.LowerIsBetter),
                    BuildRow("Stock RM Ending (Baht)", PrevPlan(ExecRow.StockRmBaht), PrevActual(ExecRow.StockRmBaht), CurPlan(ExecRow.StockRmBaht), CurActual(ExecRow.StockRmBaht), ExecDirection.LowerIsBetter),
                    BuildRow("Ending Inventory ERP (Pcs)", PrevPlan(ExecRow.EndingInvPcs), PrevActual(ExecRow.EndingInvPcs), CurPlan(ExecRow.EndingInvPcs), CurActual(ExecRow.EndingInvPcs), ExecDirection.Neutral),
                    MomRow("Stock WIP (Pcs)", PrevPlan(ExecRow.StockWipPcs), PrevActual(ExecRow.StockWipPcs), CurPlan(ExecRow.StockWipPcs), CurActual(ExecRow.StockWipPcs)),
                    MomRow("Stock FG (Pcs)", PrevPlan(ExecRow.StockFgPcs), PrevActual(ExecRow.StockFgPcs), CurPlan(ExecRow.StockFgPcs), CurActual(ExecRow.StockFgPcs)),
                },
            };

            // ── Section 4 — Expenses: Tool & Plate ──────────────────────────────
            var toolCurPlan = CurPlan(ExecRow.ToolUsed);
            var toolCurActual = CurActual(ExecRow.ToolUsed);
            var toolPrevPlan = PrevPlan(ExecRow.ToolUsed);
            var toolPrevActual = PrevActual(ExecRow.ToolUsed);

            var toolMom = MomPct(toolCurActual, toolPrevActual);
            // The box compares Plan against Actual, like Plate Service beside it — the per-bar
            // percentage the view prints under an Actual bar is that bar over the Plan bar in the
            // same group, so a group of two Actual bars can only leave those captions empty.
            var toolAch = AchPct(toolCurActual, toolCurPlan);
            var plateAch = AchPct(CurActual(ExecRow.PlateService), CurPlan(ExecRow.PlateService));

            response.Section4 = new ExecSection
            {
                Id = "tool-plate",
                Title = "Expenses — Tool & Plate",
                Subtitle = "Tool Used · Plate Service",
                BarLayout = "boxes",
                TableVariant = "full",
                BarGroups = new()
                {
                    new ExecBarGroup
                    {
                        Label = "Tool Total (Baht)",
                        Unit = "Baht",
                        DeltaKind = "ach",
                        DeltaPct = toolAch,
                        DeltaStatus = Classify(toolAch, ExecDirection.LowerIsBetter),
                        Columns = new()
                        {
                            new ExecBarColumn { Label = $"{curShort} Plan", Tone = "plan-cur", Value = toolCurPlan },
                            new ExecBarColumn { Label = $"{curShort} Actual", Tone = "actual-cur", Value = toolCurActual },
                        },
                    },
                    new ExecBarGroup
                    {
                        Label = "Plate Service (Baht)",
                        Unit = "Baht",
                        DeltaKind = "ach",
                        DeltaPct = plateAch,
                        DeltaStatus = Classify(plateAch, ExecDirection.LowerIsBetter),
                        Columns = new()
                        {
                            new ExecBarColumn { Label = $"{curShort} Plan", Tone = "plan-cur", Value = CurPlan(ExecRow.PlateService) },
                            new ExecBarColumn { Label = $"{curShort} Actual", Tone = "actual-cur", Value = CurActual(ExecRow.PlateService) },
                        },
                    },
                },
                Rows = new()
                {
                    BuildRow("Tool Total (Baht)", toolPrevPlan, toolPrevActual, toolCurPlan, toolCurActual, ExecDirection.LowerIsBetter),
                    BuildRow("Plate Service (Baht)", PrevPlan(ExecRow.PlateService), PrevActual(ExecRow.PlateService), CurPlan(ExecRow.PlateService), CurActual(ExecRow.PlateService), ExecDirection.LowerIsBetter),
                },
            };

            // Tool's headline figure is a month-on-month move, not a plan achievement —
            // grade the table row the same way the box caption does.
            response.Section4.Rows[0].MomPct = toolMom;
            response.Section4.Rows[0].Status = ClassifyMom(toolMom);

            // ── Section 5 — Labor & Personnel Expenses ──────────────────────────
            var diCurP = SumLenient(CurPlan(ExecRow.DirectLabor), CurPlan(ExecRow.IndirectLabor));
            var diCurA = SumStrict(CurActual(ExecRow.DirectLabor), CurActual(ExecRow.IndirectLabor));
            var diPrevP = SumLenient(PrevPlan(ExecRow.DirectLabor), PrevPlan(ExecRow.IndirectLabor));
            var diPrevA = SumStrict(PrevActual(ExecRow.DirectLabor), PrevActual(ExecRow.IndirectLabor));

            var otCurP = SumLenient(CurPlan(ExecRow.DirectLaborOt), CurPlan(ExecRow.IndirectLaborOt));
            var otCurA = SumStrict(CurActual(ExecRow.DirectLaborOt), CurActual(ExecRow.IndirectLaborOt));
            var otPrevP = SumLenient(PrevPlan(ExecRow.DirectLaborOt), PrevPlan(ExecRow.IndirectLaborOt));
            var otPrevA = SumStrict(PrevActual(ExecRow.DirectLaborOt), PrevActual(ExecRow.IndirectLaborOt));

            var gsaCurP = SumLenient(CurPlan(ExecRow.SalaryWelfare), CurPlan(ExecRow.SaleAdminOt), CurPlan(ExecRow.Transportation));
            var gsaCurA = SumStrict(CurActual(ExecRow.SalaryWelfare), CurActual(ExecRow.SaleAdminOt), CurActual(ExecRow.Transportation));
            var gsaPrevP = SumLenient(PrevPlan(ExecRow.SalaryWelfare), PrevPlan(ExecRow.SaleAdminOt), PrevPlan(ExecRow.Transportation));
            var gsaPrevA = SumStrict(PrevActual(ExecRow.SalaryWelfare), PrevActual(ExecRow.SaleAdminOt), PrevActual(ExecRow.Transportation));

            response.Section5 = new ExecSection
            {
                Id = "labor",
                Title = "Labor & Personnel Expenses",
                Subtitle = "Direct/Indirect · OT · Bonus & EBO · Other · Group Sale & Admin",
                BarLayout = "grouped",
                BarPanelTitle = $"{prevShort} vs {curShort} comparison (Baht)",
                TableVariant = "mom",
                BarGroups = new()
                {
                    PairBars("Direct + Indirect", prevShort, curShort, diPrevA, diCurA),
                    PairBars("OT Total", prevShort, curShort, otPrevA, otCurA),
                    PairBars("Bonus & EBO", prevShort, curShort, PrevActual(ExecRow.BonusEbo), CurActual(ExecRow.BonusEbo)),
                    PairBars("Other Expenses", prevShort, curShort, PrevActual(ExecRow.OtherExpenses5_2), CurActual(ExecRow.OtherExpenses5_2)),
                    PairBars("Group S&A", prevShort, curShort, gsaPrevA, gsaCurA),
                },
                Rows = new()
                {
                    MomRow("Direct + Indirect (Baht)", diPrevP, diPrevA, diCurP, diCurA),
                    MomRow("OT Total (Direct+Indirect) (Baht)", otPrevP, otPrevA, otCurP, otCurA),
                    MomRow("Bonus & Employee benefit (Baht)", PrevPlan(ExecRow.BonusEbo), PrevActual(ExecRow.BonusEbo), CurPlan(ExecRow.BonusEbo), CurActual(ExecRow.BonusEbo)),
                    MomRow("Other Expenses (Baht)", PrevPlan(ExecRow.OtherExpenses5_2), PrevActual(ExecRow.OtherExpenses5_2), CurPlan(ExecRow.OtherExpenses5_2), CurActual(ExecRow.OtherExpenses5_2)),
                    MomRow("Group Sale & Admin Total (Baht)", gsaPrevP, gsaPrevA, gsaCurP, gsaCurA),
                },
            };

            // ── KPI hero strip ───────────────────────────────────────────────────
            response.Kpis = new()
            {
                BuildKpi("Total Sales", "Total Sales", "Baht",
                    CurActual(ExecRow.SalesBaht), CurPlan(ExecRow.SalesBaht), PrevActual(ExecRow.SalesBaht), ExecDirection.HigherIsBetter),
                BuildKpi("FM Production", "Total used (Pcs)", "Pcs",
                    CurActual(ExecRow.ProdPcs), CurPlan(ExecRow.ProdPcs), PrevActual(ExecRow.ProdPcs), ExecDirection.HigherIsBetter),
                BuildNgKpi("%NG per FM", "Defect ratio", curNgPctActual, curNgPctPlan, prevNgPctActual),
                BuildKpi("Ending Inventory", "Stock ERP (Pcs)", "Pcs",
                    CurActual(ExecRow.EndingInvPcs), CurPlan(ExecRow.EndingInvPcs), PrevActual(ExecRow.EndingInvPcs), ExecDirection.Neutral),
            };

            return response;
        }

        // ── Helpers ───────────────────────────────────────────────────────────────

        // Value source for the Executive Summary, keyed by the worksheet R.
        //
        // This deliberately goes through the whole GetPdPlanAsync build rather than reading
        // TrnBudgetMonth directly. A leaner query was tried and was wrong: most of what the
        // summary reads is never stored. Sale "Total", "Total used (Good+Setup)" Kgs,
        // "Total NG", "Ending materials", "Ending Inventory (ERP)", "Total WIP" / "Total FG"
        // have no TrnBudgetMonth row at all — PD Plan computes them, and every Odoo-fed figure
        // (GL group mappings, GL account-code mappings, the OT module's Actual) is layered on
        // by GetPdPlanAsync too. Reading the database alone returned nulls across the board and
        // the page rendered every section empty.
        //
        // ApplyExecDerivations then reproduces the client-side derive pass (see ExecDerive.cs)
        // so the Month Total figures here are the ones PD Plan actually shows.
        private async Task<Dictionary<int, PdPlanRow>> BuildExecValuesByRAsync(int year, int month, string employeeId)
        {
            var pdPlan = await _pdPlan.GetPdPlanAsync(new PdPlanParams { Year = year, Month = month }, employeeId);
            ApplyExecDerivations(pdPlan.Sections);

            var byR = new Dictionary<int, PdPlanRow>();
            foreach (var row in pdPlan.Sections.SelectMany(s => s.Rows).Where(r => r.Kind != "spacer"))
                byR[row.R] = row;   // last write wins if two rows ever share an R

            return byR;
        }

        private static double? Val(Dictionary<int, PdPlanRow> byR, int r, int idx)
            => byR.TryGetValue(r, out var row) ? row.Values.M[idx] : null;

        // Composite Plan figures treat an unconfigured sub-item as zero (a common
        // accounting default) so a rollup isn't hidden just because one small line
        // hasn't been planned yet.
        private static double? SumLenient(params double?[] vals)
            => vals.Any(v => v.HasValue) ? vals.Sum(v => v ?? 0) : (double?)null;

        // Composite Actual figures require every sub-item to have real data — silently
        // zero-filling a missing Actual would misrepresent a partial total as complete.
        private static double? SumStrict(params double?[] vals)
            => vals.All(v => v.HasValue) ? vals.Sum(v => v!.Value) : (double?)null;

        private static double? Ratio(double? numerator, double? denominator)
            => (numerator.HasValue && denominator.HasValue && denominator.Value != 0)
                ? Math.Round(numerator.Value / denominator.Value * 100, 2)
                : (double?)null;

        private static double? AchPct(double? actual, double? plan)
            => (actual.HasValue && plan.HasValue && plan.Value != 0)
                ? Math.Round(actual.Value / plan.Value * 100, 1)
                : (double?)null;

        private static double? MomPct(double? cur, double? prev)
            => (cur.HasValue && prev.HasValue && prev.Value != 0)
                ? Math.Round((cur.Value - prev.Value) / prev.Value * 100, 1)
                : (double?)null;

        private static ExecStatus Classify(double? achPct, ExecDirection dir)
        {
            if (dir == ExecDirection.Neutral) return ExecStatus.Data;
            if (!achPct.HasValue) return ExecStatus.Data;
            var v = achPct.Value;

            if (dir == ExecDirection.HigherIsBetter)
            {
                if (v >= 98) return ExecStatus.Good;
                if (v >= 90) return ExecStatus.Watch;
                return ExecStatus.Alert;
            }

            // LowerIsBetter — at/under 100% of plan (or target) is Good.
            if (v <= 100) return ExecStatus.Good;
            if (v <= 110) return ExecStatus.Watch;
            return ExecStatus.Alert;
        }

        // Cost trends are graded far tighter than plan achievement: a 1.3% month-on-month
        // rise is already worth a Watch, where the same gap against Plan is still Good.
        private static ExecStatus ClassifyMom(double? momPct)
        {
            if (!momPct.HasValue) return ExecStatus.Data;
            var v = momPct.Value;
            if (v == 0) return ExecStatus.Flat;
            if (v < 0) return ExecStatus.Good;
            return v <= 3 ? ExecStatus.Watch : ExecStatus.Alert;
        }

        private static ExecTableRow BuildRow(string item, double? prevPlan, double? prevActual, double? curPlan, double? curActual, ExecDirection dir)
        {
            var ach = AchPct(curActual, curPlan);
            var prevAch = AchPct(prevActual, prevPlan);
            return new ExecTableRow
            {
                Item = item,
                PrevPlan = prevPlan,
                PrevActual = prevActual,
                CurPlan = curPlan,
                CurActual = curActual,
                AchPct = ach,
                MomPct = MomPct(curActual, prevActual),
                Status = Classify(ach, dir),
                AchStatus = Classify(ach, dir),
                PrevAchPct = prevAch,
                PrevStatus = Classify(prevAch, dir),
            };
        }

        private static ExecTableRow MomRow(string item, double? prevPlan, double? prevActual, double? curPlan, double? curActual)
        {
            var mom = MomPct(curActual, prevActual);
            var ach = AchPct(curActual, curPlan);
            var prevAch = AchPct(prevActual, prevPlan);
            return new ExecTableRow
            {
                Item = item,
                PrevPlan = prevPlan,
                PrevActual = prevActual,
                CurPlan = curPlan,
                CurActual = curActual,
                AchPct = ach,
                MomPct = mom,
                Status = ClassifyMom(mom),
                // Stock levels and labour cost are both lower-is-better, so the Ach. readout
                // grades that way even though the row's verdict comes from the MoM move.
                AchStatus = Classify(ach, ExecDirection.LowerIsBetter),
                PrevAchPct = prevAch,
                PrevStatus = Classify(prevAch, ExecDirection.LowerIsBetter),
            };
        }

        // §1/§2 — four bars labelled "May Plan / May Actual / Jun Plan / Jun Actual". §2 packs
        // three of these groups across one row, where the labels can run out of width — the
        // view lets them wrap there (.es-bars.compact .es-bar-label) rather than abbreviating,
        // so both sections read the months the same way.
        private static ExecBarGroup QuadBars(string label, string unit, string prevShort, string curShort, bool isNg,
            double? prevPlan, double? prevActual, double? curPlan, double? curActual)
            => new()
            {
                Label = label,
                Unit = unit,
                IsNg = isNg,
                Columns = new()
                {
                    new ExecBarColumn { Label = $"{prevShort} Plan", Tone = "plan-prev", Value = prevPlan },
                    new ExecBarColumn { Label = $"{prevShort} Actual", Tone = "actual-prev", Value = prevActual },
                    new ExecBarColumn { Label = $"{curShort} Plan", Tone = "plan-cur", Value = curPlan },
                    new ExecBarColumn { Label = $"{curShort} Actual", Tone = "actual-cur", Value = curActual },
                },
            };

        // §5 — one prev/cur Actual pair per category, all pairs sharing a scale.
        private static ExecBarGroup PairBars(string label, string prevShort, string curShort, double? prevActual, double? curActual)
        {
            var mom = MomPct(curActual, prevActual);
            return new ExecBarGroup
            {
                Label = label,
                Unit = "Baht",
                DeltaKind = "mom",
                DeltaPct = mom,
                DeltaStatus = ClassifyMom(mom),
                Columns = new()
                {
                    new ExecBarColumn { Label = prevShort, Tone = "actual-prev", Value = prevActual },
                    new ExecBarColumn { Label = curShort, Tone = "actual-cur", Value = curActual },
                },
            };
        }

        private static ExecKpiCard StatCard(string title, string unit, double? actual, double? plan, bool highlight)
        {
            var ach = AchPct(actual, plan);
            return new ExecKpiCard
            {
                Title = title,
                Unit = unit,
                Value = actual,
                PlanValue = plan,
                AchievementPct = ach,
                Highlight = highlight,
                Status = ach.HasValue ? Classify(ach, ExecDirection.LowerIsBetter) : ExecStatus.Data,
            };
        }

        // Stock detail has no plan line of its own — it is only meaningful as a move
        // against the comparison month, so it is graded like a cost trend.
        private static ExecKpiCard MomStatCard(string title, string unit, double? actual, double? prevActual)
        {
            var mom = MomPct(actual, prevActual);
            return new ExecKpiCard
            {
                Title = title,
                Unit = unit,
                Value = actual,
                PrevValue = prevActual,
                MomPct = mom,
                SubKind = "mom",
                Status = ClassifyMom(mom),
            };
        }

        private static ExecKpiCard BuildKpi(string title, string subtitle, string unit, double? actual, double? plan, double? prevActual, ExecDirection dir)
        {
            var ach = AchPct(actual, plan);
            return new ExecKpiCard
            {
                Title = title,
                Subtitle = subtitle,
                Unit = unit,
                Value = actual,
                PlanValue = plan,
                PrevValue = prevActual,
                AchievementPct = ach,
                MomPct = MomPct(actual, prevActual),
                Status = Classify(ach, dir),
            };
        }

        private static ExecKpiCard BuildNgKpi(string title, string subtitle, double? curActualPct, double? curTargetPct, double? prevActualPct)
        {
            var ach = AchPct(curActualPct, curTargetPct);
            return new ExecKpiCard
            {
                Title = title,
                Subtitle = subtitle,
                Unit = "%",
                Value = curActualPct,
                PlanValue = curTargetPct,
                PrevValue = prevActualPct,
                AchievementPct = ach,
                MomPct = MomPct(curActualPct, prevActualPct),
                Status = Classify(ach, ExecDirection.LowerIsBetter),
            };
        }
    }
}

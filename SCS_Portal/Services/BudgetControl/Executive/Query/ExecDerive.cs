using SCS_Portal.Services.BudgetControl.PdPlan;
using System.Text.RegularExpressions;

namespace SCS_Portal.Services.BudgetControl.Executive
{
    // ── PD Plan derived Month Totals, server-side ──────────────────────────────
    //
    // The Executive Summary reads each PD Plan row's Month Total Plan/Actual by R, but a large
    // part of that column is never stored anywhere: PDPlan.cshtml computes it in the browser
    // (`SalePdPlan.util.deriveAll` → `deriveSection1..6`), writing BOTH the Plan slot and the
    // Actual slot in place. Every total / rollforward / metric row the worksheet shows —
    // Sale Forecast "Total", "Total used (Good+Setup)" Kgs, "Total NG", "Ending materials",
    // "Ending Inventory (ERP)", "Total WIP" / "Total FG" — has no TrnBudgetMonth row at all, so
    // reading the database alone hands the summary nothing but nulls.
    //
    // This file ports the subset of that engine the summary's ExecRow constants actually read,
    // for the Month Total column only. Deliberately NOT ported, because no ExecRow points at
    // them: `deriveSection2` (Purchase FG ratios), the Price/Pcs and Cost/Pcs per-unit rows,
    // `applyNgPerFm` (the summary derives %NG itself from R53 ÷ R29), `applySection3Total`,
    // `deriveSection5`, `deriveSection6` (Ending Tool), and the weekly roll-forward
    // (`rollForwardWeeks` overwrites the week columns only — Month Total keeps the standalone
    // formula reproduced here).
    //
    // Row resolution mirrors the client exactly: structural, by Label/Unit/Kind, never by R —
    // so Accounting renumbering a row can't silently repoint a formula. When a source row is
    // missing (an item switched Inactive, e.g. "Add: Purchase in Month Engineer"), the null-safe
    // Add below treats it as absent rather than zero, same as the JS.
    //
    // Source of truth is still PDPlan.cshtml — line references below point at the original.
    // A formula change there must be mirrored here.
    public partial class ExecutiveSummaryService
    {
        /// Reads one slot (Plan or Actual) of a row's Month Total. Mirrors the `P` getter that
        /// `util.setDerived` hands each formula, which is what lets one expression compute the
        /// Plan pass and the Actual pass (PDPlan.cshtml `planOf` / `actualOf`).
        private delegate double? ExecSlotReader(PdPlanRow? row);

        private static double? ExecPlanM(PdPlanRow? row) => row?.Values.M[0];
        private static double? ExecActualM(PdPlanRow? row) => row?.Values.M[1];

        // Null-safe add: blank only when BOTH sides are blank, so one unconfigured component
        // doesn't wipe out the whole total (PDPlan.cshtml `add`).
        private static double? ExecAdd(double? a, double? b)
            => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);

        private static double? ExecNeg(double? v) => v == null ? null : -v;

        // ── Label/unit resolution (ports of util.rowKey / normalizeLabel / compactLabel) ──

        /// Collapses whitespace, strips a leading "-"/"–" bullet, lowercases — so
        /// "-Ending materials" and "Ending materials" resolve to the same anchor.
        private static string ExecRowKey(string? value)
            => Regex.Replace(value ?? string.Empty, @"\s+", " ").Trim()
                    .TrimStart('-', '–', ' ')
                    .ToLowerInvariant();

        /// Whitespace-collapsed lowercase, bullet NOT stripped — deriveSection3's own
        /// `normalizeLabel`, kept separate so the two passes keep matching what they matched
        /// on the client.
        private static string ExecLabelKey(string? value)
            => Regex.Replace(value ?? string.Empty, @"\s+", " ").Trim().ToLowerInvariant();

        private static string ExecCompactKey(string? value)
            => new string((value ?? string.Empty).Where(c => !char.IsWhiteSpace(c)).ToArray()).ToLowerInvariant();

        private static PdPlanRow? ExecByKeyIn(List<PdPlanRow> rows, params string[] labels)
        {
            var wanted = labels.Select(ExecRowKey).ToHashSet();
            return rows.FirstOrDefault(r => wanted.Contains(ExecRowKey(r.Label)));
        }

        private static PdPlanRow? ExecByLabel(List<PdPlanRow> rows, params string[] labels)
        {
            var wanted = labels.Select(ExecLabelKey).ToHashSet();
            return rows.FirstOrDefault(r => wanted.Contains(ExecLabelKey(r.Label)));
        }

        private static PdPlanRow? ExecByLabelContaining(List<PdPlanRow> rows, string label)
        {
            var wanted = ExecLabelKey(label);
            return rows.FirstOrDefault(r => ExecLabelKey(r.Label).Contains(wanted));
        }

        /// itemRow → the row of its group carrying `unit` (itemRow itself, else the nearest
        /// blank-label row after it, stopping at the next labeled row). The unit check comes
        /// before the label check, so an item whose Baht figure lives on the *next* item's
        /// first row (Category 4's "Add: Purchase in Month PD" → "PD") still resolves —
        /// matching PDPlan.cshtml `unitRowForItem`.
        private static PdPlanRow? ExecUnitRowForItem(List<PdPlanRow> rows, PdPlanRow? itemRow, string unit)
        {
            if (itemRow == null) return null;
            if (itemRow.Unit == unit) return itemRow;
            for (var i = rows.IndexOf(itemRow) + 1; i < rows.Count; i++)
            {
                if (rows[i].Unit == unit) return rows[i];
                if (!string.IsNullOrEmpty(rows[i].Label)) return null;
            }
            return null;
        }

        private static PdPlanRow? ExecPcsRowForItem(List<PdPlanRow> rows, PdPlanRow? itemRow)
            => ExecUnitRowForItem(rows, itemRow, "Pcs");

        private static PdPlanRow? ExecBahtRowForItem(List<PdPlanRow> rows, PdPlanRow? itemRow)
            => ExecUnitRowForItem(rows, itemRow, "Baht");

        /// Nearest Pcs row after `anchor` within the same item group. Some anchors (e.g. the
        /// "3.2 PD-Plan (EN)" sub-header) carry an extra blank-label Kgs row first, so a flat
        /// +1 isn't reliable.
        private static PdPlanRow? ExecPcsAfter(List<PdPlanRow> rows, PdPlanRow? anchor)
        {
            if (anchor == null) return null;
            for (var i = rows.IndexOf(anchor) + 1; i < rows.Count; i++)
            {
                if (rows[i].Unit == "Pcs") return rows[i];
                if (!string.IsNullOrEmpty(rows[i].Label)) return null;
            }
            return null;
        }

        private static PdPlanRow? ExecPcsAtOrAfter(List<PdPlanRow> rows, PdPlanRow? anchor)
            => anchor?.Unit == "Pcs" ? anchor : ExecPcsAfter(rows, anchor);

        /// Mirror of ExecPcsAfter — Rework/Hold blocks put their blank-label Pcs base directly
        /// *before* their NG row.
        private static PdPlanRow? ExecPcsBefore(List<PdPlanRow> rows, PdPlanRow? anchor)
        {
            if (anchor == null) return null;
            for (var i = rows.IndexOf(anchor) - 1; i >= 0; i--)
            {
                if (rows[i].Unit == "Pcs") return rows[i];
                if (!string.IsNullOrEmpty(rows[i].Label)) return null;
            }
            return null;
        }

        private static PdPlanRow? ExecRowBefore(List<PdPlanRow> rows, PdPlanRow? anchor, Func<PdPlanRow, bool> predicate)
        {
            if (anchor == null) return null;
            for (var i = rows.IndexOf(anchor) - 1; i >= 0; i--)
                if (predicate(rows[i])) return rows[i];
            return null;
        }

        // ── Write helpers ─────────────────────────────────────────────────────

        /// Computes one cell from `fn` for BOTH the Plan slot and the Actual slot of Month
        /// Total, exactly as the source workbook derives its Actual column by copying the Plan
        /// formula and shifting the column (BI→BJ). No-op if the row is missing.
        private static void ExecSetMonth(PdPlanRow? row, Func<ExecSlotReader, double?> fn)
        {
            if (row == null) return;
            row.Values.M[0] = fn(ExecPlanM);
            row.Values.M[1] = fn(ExecActualM);
        }

        /// An opening-balance row has no Actual of its own — the period starts wherever the
        /// plan says it starts, so the workbook mirrors Plan into Actual (BJ67=BI67, BJ95=BI95).
        /// Must run before anything that consumes those Actuals.
        private static void ExecMirrorPlanToActual(params PdPlanRow?[] rows)
        {
            foreach (var row in rows.Where(r => r != null))
                row!.Values.M[1] = row.Values.M[0];
        }

        /// Section 1 ("Sale Forecast") structural convention: every sub-group is a
        /// [Pcs, Baht, Price/Pcs] row triplet, the final one (Pcs row with kind "total") rolling
        /// up every group before it. Detected purely by row shape, not by category title.
        private static List<(PdPlanRow Pcs, PdPlanRow Baht, PdPlanRow Price)> ExecSection1Triplets(List<PdPlanRow> rows)
        {
            var list = rows.Where(r => r.Kind != "spacer" && r.Kind != "sub").ToList();
            var triplets = new List<(PdPlanRow, PdPlanRow, PdPlanRow)>();
            for (var i = 0; i + 2 < list.Count; i++)
            {
                if (list[i].Unit == "Pcs" && list[i + 1].Unit == "Baht" && list[i + 2].Unit == "Price/Pcs")
                    triplets.Add((list[i], list[i + 1], list[i + 2]));
            }
            return triplets;
        }

        // ── Entry point ───────────────────────────────────────────────────────

        /// Runs every derived-Month-Total pass the Executive Summary depends on, in dependency
        /// order — Section 4 reads Section 1's derived Sale total and Section 3's derived Net
        /// Output, so it must go last (PDPlan.cshtml `deriveAll`). Mutates `sections` in place.
        private static void ApplyExecDerivations(List<PdPlanSection> sections)
        {
            if (sections.Count == 0) return;
            var allRows = sections.SelectMany(s => s.Rows.Where(r => r.Kind != "spacer")).ToList();

            DeriveExecSection1(sections[0]);
            DeriveExecSection3(sections, allRows);
            DeriveExecSection4(sections, allRows);
        }

        /// Section 1 — the trailing "Total" triplet's Pcs/Baht is the sum of every group before
        /// it, on both Plan and Actual (PDPlan.cshtml `deriveSection1`). Nothing in Section 1 is
        /// entered independently, so without this ExecRow.SalesPcs/SalesBaht are always null.
        private static void DeriveExecSection1(PdPlanSection section)
        {
            var triplets = ExecSection1Triplets(section.Rows);
            if (triplets.Count < 2) return;

            var total = triplets[^1];
            if (total.Pcs.Kind != "total") return;
            var components = triplets.Take(triplets.Count - 1).ToList();

            for (var slot = 0; slot <= 1; slot++)
            {
                total.Pcs.Values.M[slot] = components.Aggregate((double?)null, (acc, t) => ExecAdd(acc, t.Pcs.Values.M[slot]));
                total.Baht.Values.M[slot] = components.Aggregate((double?)null, (acc, t) => ExecAdd(acc, t.Baht.Values.M[slot]));
            }
        }

        /// Section 3 — "Total used (Good+Setup)" Kgs, every per-block NG Plan quantity, the
        /// "Total NG" rollup and "Net Output" (PDPlan.cshtml `deriveSection3`).
        private static void DeriveExecSection3(List<PdPlanSection> sections, List<PdPlanRow> allRows)
        {
            var pdOutputRow = ExecByLabel(allRows, "PD output (Good+NG)");
            var setupRow = ExecByLabel(allRows, "Setup");
            var totalUsedRow = ExecByLabel(allRows, "Total used (Good+Setup)");
            var totalUsedPcsRow = ExecPcsAtOrAfter(allRows, totalUsedRow);
            var enPcsRow = ExecPcsAtOrAfter(allRows, ExecByLabel(allRows, "3.2 PD-Plan (EN)"));

            // Total used — a genuine additive bookkeeping total, so both Plan and Actual are
            // summed. The Pcs row beside it is entered, not derived; only the Kgs row is.
            if (pdOutputRow != null && setupRow != null && totalUsedRow != null)
            {
                for (var slot = 0; slot <= 1; slot++)
                    totalUsedRow.Values.M[slot] = ExecAdd(pdOutputRow.Values.M[slot], setupRow.Values.M[slot]);

                ApplyExecNgRate(totalUsedPcsRow, ExecByLabel(allRows, "NG FM"), 0.007);
            }

            // Per-block NG Plan = that block's Pcs base × its planning rate. The Actual (the real
            // defect count) is left untouched — the rate is a planning assumption only.
            ApplyExecNgRate(enPcsRow, ExecByLabel(allRows, "NG EN"), 0.0056);
            ApplyExecNgRate(ExecPcsAtOrAfter(allRows, ExecByLabel(allRows, "PD-Plan (TP)", "3.3 PD-Plan (TP)")),
                ExecByLabel(allRows, "NG TP"), 0.0003);
            ApplyExecNgRate(ExecPcsAtOrAfter(allRows, ExecByLabelContaining(allRows, "PD-Plan (CT)")),
                ExecByLabel(allRows, "NG CT"), 0.0121);
            ApplyExecNgRate(ExecPcsAtOrAfter(allRows, ExecByLabelContaining(allRows, "PD-Plan (FI)")),
                ExecByLabel(allRows, "NG FI"), 0.0062);
            ApplyExecNgRate(ExecPcsBefore(allRows, ExecByLabel(allRows, "NG Rework")),
                ExecByLabel(allRows, "NG Rework"), 0.5);

            // The Hold NG line is the final generic "NG" Pcs row before Total NG — resolved
            // structurally so renaming the Hold header can't detach it from its own base.
            var holdNgRow = ExecRowBefore(allRows, ExecByLabel(allRows, "Total NG (FM &TP&FI &Other)"),
                row => row.Unit == "Pcs" && ExecLabelKey(row.Label) == "ng");
            ApplyExecNgRate(ExecPcsBefore(allRows, holdNgRow), holdNgRow, 0.1);

            ApplyExecNgTotal(allRows);

            // Net Output — feeds Section 4's Inventory chain and its Baht side feeds
            // "Less: Used in Month".
            var netOutputItemRow = ExecByLabel(allRows, "Net Output");
            var netOutputRow = ExecPcsRowForItem(allRows, netOutputItemRow);
            var netOutputBahtRow = ExecBahtRowForItem(allRows, netOutputItemRow);
            var totalNgRow = ExecPcsRowForItem(allRows, ExecByLabel(allRows, "Total NG (FM &TP&FI &Other)"));
            var stockVarianceRow = ExecPcsRowForItem(allRows, ExecByLabel(allRows, "Less: Stock variance (By PD STD)"));
            var stockOutOtherRow = ExecPcsRowForItem(allRows, ExecByLabel(allRows, "Less: Stock out other"));

            // Net Output = Total used Pcs + PD-Plan (EN) Pcs + Less: Stock variance +
            // Less: Stock out other − Total NG. Every input is optional and defaults to 0;
            // blank only when all five are unfilled.
            if (netOutputRow != null && totalNgRow != null && totalUsedPcsRow != null && enPcsRow != null)
            {
                ExecSetMonth(netOutputRow, P =>
                {
                    var parts = new[]
                    {
                        P(totalUsedPcsRow), P(enPcsRow), P(stockVarianceRow), P(stockOutOtherRow), P(totalNgRow)
                    };
                    if (parts.All(v => v == null)) return null;
                    return (parts[0] ?? 0) + (parts[1] ?? 0) + (parts[2] ?? 0) + (parts[3] ?? 0) - (parts[4] ?? 0);
                });
            }

            // Net Output [Baht] = "NG FM" Baht + "NG EN" Baht — both entered directly.
            var ngFmBahtRow = ExecBahtRowForItem(allRows, ExecByLabel(allRows, "NG FM"));
            var ngEnBahtRow = ExecBahtRowForItem(allRows, ExecByLabel(allRows, "NG EN"));
            ExecSetMonth(netOutputBahtRow, P =>
            {
                var fm = P(ngFmBahtRow);
                var en = P(ngEnBahtRow);
                return (fm == null && en == null) ? null : (fm ?? 0) + (en ?? 0);
            });
        }

        /// NG [Pcs] Plan = base Pcs Plan × rate. Plan-only by design (PDPlan.cshtml
        /// `applyNgRate`): the Actual is the real Odoo defect count and never involves the rate.
        private static void ApplyExecNgRate(PdPlanRow? baseRow, PdPlanRow? ngRow, double rate)
        {
            if (ngRow == null) return;
            if (baseRow == null || baseRow.Unit != "Pcs") return;
            var basePcs = baseRow.Values.M[0];
            ngRow.Values.M[0] = basePcs.HasValue ? basePcs.Value * rate : null;
        }

        /// Total NG = the Plan/Actual sum of every Pcs row whose label is "NG" or starts with
        /// "NG " — discovered from the sheet, so a new NG line can't be silently excluded
        /// (PDPlan.cshtml `applyNgTotal`).
        private static void ApplyExecNgTotal(List<PdPlanRow> allRows)
        {
            var totalItemRow = allRows.FirstOrDefault(r => ExecCompactKey(r.Label) == "totalng(fm&tp&fi&other)");
            var totalRow = ExecPcsRowForItem(allRows, totalItemRow);
            if (totalRow == null) return;

            var ngRows = allRows.Where(r =>
            {
                if (r == totalRow || r.Unit != "Pcs") return false;
                var label = ExecLabelKey(r.Label);
                return label == "ng" || label.StartsWith("ng ");
            }).ToList();
            if (ngRows.Count == 0) return;

            for (var slot = 0; slot <= 1; slot++)
            {
                var s = slot;
                totalRow.Values.M[s] = ngRows.Aggregate((double?)null, (acc, row) => ExecAdd(acc, row.Values.M[s]));
            }
        }

        /// Section 4 — the raw-material roll-forward ("Ending materials" Kgs/Baht) and the
        /// Inventory WIP/FG chain ("Ending Inventory (ERP)", "Total WIP", "Total FG"), Month
        /// Total only (PDPlan.cshtml `deriveSection4`). The weekly carry-in is skipped: it
        /// overwrites the week columns only and leaves Month Total on the standalone formula.
        private static void DeriveExecSection4(List<PdPlanSection> sections, List<PdPlanRow> allRows)
        {
            // The Materials category owns both blocks; scope intra-section lookups to it so
            // labels that repeat elsewhere (e.g. "-Less: Used in Month", also in Stock Tool)
            // can't bind across categories.
            var matSec = sections.FirstOrDefault(s => s.Rows.Any(r =>
                ExecRowKey(r.Label) is "ending materials" or "stock beginning (erp)"));
            if (matSec == null) return;
            var mat = matSec.Rows.Where(r => r.Kind != "spacer").ToList();

            // Cross-section anchors (unique labels → search the full flattened list).
            var s1 = ExecSection1Triplets(sections[0].Rows);
            var saleTotalPcs = s1.Count > 0 ? s1[^1].Pcs : null;
            var purchaseFgPcs = ExecPcsRowForItem(allRows, ExecByKeyIn(allRows, "purchase fg"));
            var netOutputItem = ExecByKeyIn(allRows, "net output");
            var netOutputPcs = ExecPcsRowForItem(allRows, netOutputItem);
            var netOutputBaht = ExecBahtRowForItem(allRows, netOutputItem);
            var totalUsedKgs = ExecUnitRowForItem(allRows, ExecByKeyIn(allRows, "total used (good+setup)"), "Kgs");
            var enKgs = ExecUnitRowForItem(allRows, ExecByKeyIn(allRows, "3.2 pd-plan (en)"), "Kgs");

            // ── Raw-material roll-forward (Kgs & Baht) ──────────────────────
            var beginItem = ExecByKeyIn(mat, "beginning raw material");
            var addPdItem = ExecByKeyIn(mat, "add: purchase in month pd");
            var addEngItem = ExecByKeyIn(mat, "add: purchase in month engineer");
            var usedItem = ExecByKeyIn(mat, "less: used in month");
            var endItem = ExecByKeyIn(mat, "ending materials");

            PdPlanRow? Kgs(PdPlanRow? it) => ExecUnitRowForItem(mat, it, "Kgs");
            PdPlanRow? Baht(PdPlanRow? it) => ExecUnitRowForItem(mat, it, "Baht");

            var beginKgs = Kgs(beginItem);
            var beginBaht = Baht(beginItem);
            var addPdKgs = Kgs(addPdItem);
            var addPdBaht = Baht(addPdItem);
            var addEngKgs = Kgs(addEngItem);
            var addEngBaht = Baht(addEngItem);

            // Opening balance first — Ending (below) reads its Actual.
            ExecMirrorPlanToActual(beginKgs, beginBaht);

            // Less: Used = −(Total used (Good+Setup) Kgs + PD-Plan (EN) Kgs) ; Baht = −Net Output Baht.
            var usedKgs = Kgs(usedItem);
            var usedBaht = Baht(usedItem);
            ExecSetMonth(usedKgs, P => ExecNeg(ExecAdd(P(totalUsedKgs), P(enKgs))));
            ExecSetMonth(usedBaht, P => ExecNeg(P(netOutputBaht)));

            // Ending = Beginning + Add(PD) + Add(Engineer) + Used  (Used already negative).
            ExecSetMonth(Kgs(endItem), P => ExecAdd(ExecAdd(P(beginKgs), P(addPdKgs)), ExecAdd(P(usedKgs), P(addEngKgs))));
            ExecSetMonth(Baht(endItem), P => ExecAdd(ExecAdd(P(beginBaht), P(addPdBaht)), ExecAdd(P(usedBaht), P(addEngBaht))));

            // ── Inventory WIP/FG (all Pcs) ─────────────────────────────────
            PdPlanRow? InvRow(string label) => ExecUnitRowForItem(mat, ExecByKeyIn(mat, label), "Pcs");

            var stockBeginRow = InvRow("stock beginning (erp)");
            var addPurchaseFgRow = InvRow("add : purchase fg");
            var addPdOutputRow = InvRow("add : pd output");
            var totalInvRow = InvRow("total inventory for sale");
            var lessSaleRow = InvRow("less : sale in month");
            // "Less : Adj.Stock" carries no unit in the sheet, so the Pcs lookup can't reach it —
            // grab the item row itself. Excel's Ending Inventory = SUM(Total Inv .. Adj.Stock),
            // so omitting it inflates Ending.
            var adjStockRow = ExecByKeyIn(mat, "less : adj.stock");
            var endingInvRow = InvRow("ending inventory (erp)");
            var stockDiffRow = InvRow("stock diff");
            var stockCountRow = InvRow("stock count");
            var totalWipRow = InvRow("total wip");
            var totalFgRow = InvRow("total fg");
            var totalWipFgRow = InvRow("total wip & fg");
            var detailHeader = ExecByKeyIn(mat, "detail stock ending (stock count)");

            // Opening balances first — Total Inventory and Stock Count read their Actual.
            ExecMirrorPlanToActual(stockBeginRow, stockDiffRow);

            // Sums every Pcs row strictly between two anchors, so a newly added WIP/FG detail
            // line is included automatically.
            Func<ExecSlotReader, double?> SumPcsBetween(PdPlanRow? startRow, PdPlanRow? endRow)
            {
                var components = new List<PdPlanRow>();
                if (startRow != null && endRow != null)
                {
                    var lo = mat.IndexOf(startRow);
                    var hi = mat.IndexOf(endRow);
                    if (lo >= 0 && hi >= 0 && hi > lo)
                        components = mat.GetRange(lo + 1, hi - lo - 1).Where(r => r.Unit == "Pcs").ToList();
                }
                return P => components.Aggregate((double?)null, (acc, r) => ExecAdd(acc, P(r)));
            }

            ExecSetMonth(addPurchaseFgRow, P => P(purchaseFgPcs));
            ExecSetMonth(addPdOutputRow, P => P(netOutputPcs));
            ExecSetMonth(totalInvRow, P => ExecAdd(ExecAdd(P(stockBeginRow), P(addPurchaseFgRow)), P(addPdOutputRow)));
            ExecSetMonth(lessSaleRow, P => ExecNeg(P(saleTotalPcs)));
            // Ending Inventory rounds both sides (Excel ROUND). Math.Floor(x + 0.5) reproduces
            // JS Math.round's half-up rule rather than .NET's default banker's rounding.
            ExecSetMonth(endingInvRow, P =>
            {
                var t = ExecAdd(ExecAdd(P(totalInvRow), P(lessSaleRow)), P(adjStockRow));
                return t == null ? null : Math.Floor(t.Value + 0.5);
            });
            ExecSetMonth(totalWipRow, SumPcsBetween(detailHeader, totalWipRow));
            ExecSetMonth(totalFgRow, SumPcsBetween(totalWipRow, totalFgRow));
            ExecSetMonth(totalWipFgRow, P => ExecAdd(P(totalWipRow), P(totalFgRow)));
            ExecSetMonth(stockCountRow, P => ExecAdd(P(endingInvRow), P(stockDiffRow)));
        }
    }
}

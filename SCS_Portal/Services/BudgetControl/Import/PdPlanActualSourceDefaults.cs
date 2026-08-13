namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService
    {
        /// <summary>
        /// One row's Odoo actual wiring, expressed in code instead of in a seed script.
        /// </summary>
        /// <param name="ItemId">MasBudgetItem.budget_item_id.</param>
        /// <param name="RowR">MasBudgetItemRow.budget_item_row_r — paired with ItemId this is the
        /// stable worksheet address the seed scripts have always matched on, because row identity
        /// values differ per environment.</param>
        /// <param name="Unit">The unit the row is expected to carry. Checked before the default is
        /// applied, so a worksheet edit that moves this address to a different row makes the sync
        /// report the mismatch rather than silently pulling the wrong figure into it.</param>
        /// <param name="SourceType">A PdPlanActualSourceType constant — a typo is a compile error
        /// here, unlike the free-text value a seed script writes.</param>
        /// <param name="Codes">mapping_code values; several only for the source types that accept a
        /// comma-separated list (stock-valuation category IDs, GL account codes).</param>
        private sealed record PdPlanActualSourceDefault(
            int ItemId,
            int RowR,
            string Unit,
            string SourceType,
            string[] Codes);

        /// <summary>
        /// The Odoo wiring for every PD Plan row that pulls one, used whenever the row carries no
        /// MasBudgetItemRowMapping of its own. A database row always wins — this is the fallback
        /// that lets a freshly restored database sync without a seed script being run first.
        /// </summary>
        /// <remarks>
        /// Why this lives in code: SCS_Portal/Data/Sql is excluded from the repository
        /// (.gitignore), so seeds never travelled with the commits that added their source types.
        /// A developer who pulled the code got the reader but not the wiring, and the sync then
        /// skipped those rows silently — no error, just blank weeks. Every other Odoo integration
        /// in this solution (Services/Odoo/*) already keeps its query in C# for the same reason.
        ///
        /// Deliberately NOT listed here:
        ///   - ExpenseGlGroup / ExpenseGlAccountCode rows. Accounting maintains those through the
        ///     PD Plan UI (UpdateBudgetItemRowMappingAsync permits exactly those two), so they are
        ///     user data, not deployment configuration.
        ///   - item 5 / r=19 "Import expenses (FG)". Its actual_source_type in the database reads
        ///     "OdooImportChargeFg", which matches no PdPlanActualSourceType constant, so the row
        ///     has never synced. Listing it here would start populating a row that has always been
        ///     blank; that is a business decision, not a refactor.
        ///
        /// Keeping it current: this table is the source of truth going forward. Adding a row to
        /// PD Plan that pulls from Odoo means adding an entry here — no SQL, no seed to hand over.
        /// </remarks>
        private static readonly PdPlanActualSourceDefault[] PdPlanActualSourceDefaults =
        {
            // ── 1-2. Sale Forecast (invoice lines by product-code prefix) ──────────────
            new(  1,    6, "Pcs",  PdPlanActualSourceType.OdooInvoiceLineNamePrefix,        new[] { "[PT-%" }),
            new(  1,    7, "Baht", PdPlanActualSourceType.OdooInvoiceLineNamePrefix,        new[] { "[PT-%" }),
            new(  2,    9, "Pcs",  PdPlanActualSourceType.OdooInvoiceLineNamePrefix,        new[] { "[FG-%" }),
            new(  2,   10, "Baht", PdPlanActualSourceType.OdooInvoiceLineNamePrefix,        new[] { "[FG-%" }),

            // ── 2.x Purchase FG (goods receipts for a stock category) ──────────────────
            new(  4,   17, "Pcs",  PdPlanActualSourceType.OdooStockValuationLayer,          new[] { "WORK_IN_PROCESS_TRADING" }),
            new(  4,   18, "Baht", PdPlanActualSourceType.OdooStockValuationLayer,          new[] { "WORK_IN_PROCESS_TRADING" }),

            // ── 3.1 FM (keyed off the MO's raw components) ─────────────────────────────
            new(  7,   26, "Kgs",  PdPlanActualSourceType.OdooMrpRawMaterial,               new[] { "RM-_PD_OUT_KG" }),
            new(  8,   27, "Kgs",  PdPlanActualSourceType.OdooMrpRawMaterial,               new[] { "RM-_SETUP_KG" }),
            new(  9,   29, "Pcs",  PdPlanActualSourceType.OdooMrpRawMaterial,               new[] { "RM-_TOTAL_USED_PCS" }),
            new( 10,   30, "Pcs",  PdPlanActualSourceType.OdooMrpRawMaterial,               new[] { "RM-_NG_QTY" }),
            new( 10,   32, "Baht", PdPlanActualSourceType.OdooMrpRawMaterial,               new[] { "RM-_VALUE_BAHT" }),

            // ── 3.3-3.5 TP / CT / FI (keyed off the MO's name or origin) ───────────────
            new( 13,   38, "Pcs",  PdPlanActualSourceType.OdooMrpProduction,                new[] { "TP_OK_QTY" }),
            new( 14,   39, "Pcs",  PdPlanActualSourceType.OdooMrpProduction,                new[] { "TP_NG_QTY" }),
            new( 15,   41, "Pcs",  PdPlanActualSourceType.OdooMrpProduction,                new[] { "CT_OK_QTY" }),
            new( 16,   42, "Pcs",  PdPlanActualSourceType.OdooMrpProduction,                new[] { "CT_NG_QTY" }),
            new( 17,   44, "Pcs",  PdPlanActualSourceType.OdooMrpProduction,                new[] { "FI_OK_QTY" }),
            new( 18,   45, "Pcs",  PdPlanActualSourceType.OdooMrpProduction,                new[] { "FI_NG_QTY" }),

            // ── 3.6 Plan Rework (the FI runs whose log_note says งานล้าง) ──────────────
            new( 19,   47, "Pcs",  PdPlanActualSourceType.OdooMrpProductionLogNote,         new[] { "FI|งานล้าง|OK_QTY" }),
            new( 20,   48, "Pcs",  PdPlanActualSourceType.OdooMrpProductionLogNote,         new[] { "FI|งานล้าง|NG_QTY" }),

            // ── 4. Materials ──────────────────────────────────────────────────────────
            new( 29,   67, "Kgs",  PdPlanActualSourceType.OdooStockValuationBeginningBalance, new[] { "39" }),
            new( 29,   68, "Baht", PdPlanActualSourceType.OdooStockValuationBeginningBalance, new[] { "39" }),
            new( 30,   69, "Kgs",  PdPlanActualSourceType.OdooStockValuationProductCode,    new[] { "RM%" }),
            new( 30, 3001, "Baht", PdPlanActualSourceType.OdooStockValuationProductCode,    new[] { "RM%" }),

            // ── 5.1 Tool / Plate / Packing / Trial & Modify (weekly GL) ────────────────
            new( 73,  125, "Baht", PdPlanActualSourceType.OdooMoveLineAccountCode,          new[] { "51001", "51002", "51003", "51008" }),
            new( 76,  128, "Baht", PdPlanActualSourceType.OdooMoveLineAccountCode,          new[] { "62101" }),
            new( 77,  129, "Baht", PdPlanActualSourceType.OdooMoveLineAccountCode,          new[] { "62200" }),
            new( 79,  131, "Baht", PdPlanActualSourceType.OdooMoveLineAccountCode,          new[] { "52100" }),
            new( 80,  132, "Baht", PdPlanActualSourceType.OdooMoveLineAccountCode,          new[] { "62500" }),

            // ── 6. Tooling (receipts, usage, import charge) ────────────────────────────
            new(102,  172, "Pcs",  PdPlanActualSourceType.OdooStockValuationLayer,          new[] { "40", "41" }),
            new(102,  173, "Baht", PdPlanActualSourceType.OdooStockValuationLayer,          new[] { "40", "41" }),
            new(103,  174, "Baht", PdPlanActualSourceType.OdooImportChargeNeg,              new[] { "ค่านำเข้า-ค่าขนส่ง - TL-%" }),
            new(104,  175, "Pcs",  PdPlanActualSourceType.OdooStockValuationUsage,          new[] { "40", "41" }),
            new(104,  176, "Baht", PdPlanActualSourceType.OdooStockValuationUsage,          new[] { "40", "41" }),
        };
    }
}

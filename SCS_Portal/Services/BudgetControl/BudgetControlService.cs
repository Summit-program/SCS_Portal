using Microsoft.Extensions.Caching.Memory;
using SCS_Portal.Data;
using SCS_Portal.Models.BudgetControl;
using SCS_Portal.Services.Odoo;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService : IBudgetControlService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IEmployeeLookupService _employeeLookup;
        private readonly IGlAccountService _glAccountService;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;

        // field นี้ใช้ร่วมกันทั้ง partial class BudgetControlService (C# ไม่มีกลไก
        // จำกัด field ต่อ partial file) ปัจจุบันใช้จริงใน: ManageAccountCodes.cs
        // (GetGlDeptMappingsAsync, GetTigerDepartmentsAsync), ManageOtDeptGroups.cs
        // (GetOtDeptGroupMappingsAsync) และ Query/GetPersonBudgetRole.cs
        // (GetPersonDeptCodeAsync) — ทั้งหมดเป็น known deviation ที่ต้องการ
        // deptCode/deptName ของแผนก (ทั้งบริษัทหรือรายคน) ซึ่ง IEmployeeLookupService
        // ยังไม่รองรับ — ห้ามเพิ่มการใช้งานจุดใหม่โดยไม่ปรึกษาก่อน
        private readonly ApplicationDBContext _tigercontext;

        public BudgetControlService(S1DigitalizeDBContext s1context, IEmployeeLookupService employeeLookup, IGlAccountService glAccountService, ApplicationDBContext tigercontext, IConfiguration config, IHttpClientFactory httpClientFactory, IMemoryCache cache)
        {
            _s1context = s1context;
            _employeeLookup = employeeLookup;
            _glAccountService = glAccountService;
            _tigercontext = tigercontext;
            _config = config;
            _httpClientFactory = httpClientFactory;
            _cache = cache;
        }

        // Builds an unauthenticated Odoo RPC client (callers authenticate).
        // Mirrors GlAccountService.BuildClient(); used by the expense-actual preview flow.
        private OdooRpcClient BuildOdooClient()
        {
            var http = _httpClientFactory.CreateClient("Odoo");
            var baseUrl = _config["Odoo:BaseUrl"] ?? throw new InvalidOperationException("Odoo:BaseUrl not configured");
            return new OdooRpcClient(http, baseUrl);
        }

        /// <summary>
        /// A worksheet row's R — its stable address within its item, and the half of
        /// (item id, R) that every baseline and every seed script has always matched on.
        /// </summary>
        /// <remarks>
        /// budget_item_row_r is nullable: rows that predate the column fall back to a value
        /// derived from their item and position. Kept in one place because the fallback is now
        /// read by the Odoo sync, its code-side defaults and the worksheet bootstrap alike — three
        /// copies of the same arithmetic would only have to agree forever.
        /// </remarks>
        private static int WorksheetRowR(int itemId, int? rowR, int rowOrder)
            => rowR ?? (itemId * 100 + rowOrder - 1);

        private static int WorksheetRowR(MasBudgetItemRowModel row)
            => WorksheetRowR(row.budget_item_id, row.budget_item_row_r, row.budget_item_row_order);

        /// <summary>
        /// The row at a worksheet address, or null if that address no longer resolves. The address
        /// is (item id, R) — what the code-side baselines and every seed script before them have
        /// always matched on.
        /// </summary>
        private static MasBudgetItemRowModel? FindWorksheetRow(
            IEnumerable<MasBudgetItemRowModel> rows, int itemId, int rowR)
            => rows.FirstOrDefault(r => r.budget_item_id == itemId && WorksheetRowR(r) == rowR);

        // Man / Man-Plan-OT are a headcount, not a running total: the month carries the figure
        // of its LAST week that reports one (a dept staffed 52,52,52,53 ends the month at 53,
        // not 209). Hrs/Baht are the opposite — those really do sum across the weeks.
        private static int LastWeekHeadcount(IEnumerable<TrnOTWeekModel> weeks, Func<TrnOTWeekModel, int?> pick)
            => weeks.Where(w => (pick(w) ?? 0) != 0)
                    .OrderBy(w => w.ot_week_no)
                    .Select(pick)
                    .LastOrDefault() ?? 0;

        /// <summary>
        /// A month's headcount figure, which the weeks may seed but must never overwrite.
        /// The "OT yy" sheet types Man / Man-Plan-OT straight into the monthly block (Aug's
        /// LO/LP are constants) and repeats the same headcount in each week, while only the
        /// monthly Hrs/Baht are week formulas (LQ = <c>=KC+KM+KW+LG</c>). So the import owns
        /// these columns; a month that has never carried one — keyed through the dashboard
        /// with no workbook behind it — takes the weeks' headcount once so the Monthly tab
        /// isn't blank, and keeps it from then on.
        /// </summary>
        private static int? SeedMonthHeadcount(int? current, IEnumerable<TrnOTWeekModel> weeks,
                                               Func<TrnOTWeekModel, int?> pick)
        {
            if (current is not (null or 0)) return current;
            var seed = LastWeekHeadcount(weeks, pick);
            return seed != 0 ? seed : current;
        }

        // Fixed set of units selectable per row — mirrors the units the legacy hardcoded sheet
        // used, so a user-picked unit formats consistently (fmt()/isPct()/isPrice() on the
        // frontend match against these exact strings).
        internal static readonly string[] BudgetItemUnitOptions =
        {
            "Pcs", "Baht", "Kgs", "Cost/Kgs", "Cost/Pcs", "Price/Pcs",
            "%NG", "% NG Rework", "% NG per FM",
            "% Cost per unit/Price (FM)", "% Cost per unit/Price (TD)", "% Pur TD/Sale TD",
            "% Per cost mat /Selling price", "% Ending Inv/Sale Plan(Qty)", "% Per sale (Price/Unit)",
            "% Stock Materials per sale"
        };

        // The legal values for MasBudgetItemRow.actual_source_type — one source of truth so a
        // typo in C# fails to compile instead of silently matching nothing.
        internal static class PdPlanActualSourceType
        {
            public const string OdooInvoiceLineNamePrefix = "OdooInvoiceLineNamePrefix";
            public const string OdooMrpProduction = "OdooMrpProduction";

            /// <summary>
            /// The same name/origin MO population as OdooMrpProduction, narrowed to the MOs whose
            /// log_note carries a keyword (3.6 Plan Rework counts the "งานล้าง" runs). Kept as its
            /// own source type because the mapping code has to carry that keyword as a third part,
            /// and because the NG reason_id filter is deliberately not applied here — the rework
            /// block counts every NG piece on the runs it selects.
            /// </summary>
            public const string OdooMrpProductionLogNote = "OdooMrpProductionLogNote";

            /// <summary>
            /// FM production, identified by the MO's raw components rather than its name/origin:
            /// domain ("move_raw_ids.product_id", "ilike", &lt;token&gt;). Kept separate from
            /// OdooMrpProduction because the domain differs and the NG reason_id filter does not
            /// apply here — the business counts every NG piece on an RM- run.
            /// </summary>
            public const string OdooMrpRawMaterial = "OdooMrpRawMaterial";
            public const string ExpenseGlGroup = "ExpenseGlGroup";
            public const string ExpenseGlAccountCode = "ExpenseGlAccountCode";
            public const string OdooStockValuationLayer = "OdooStockValuationLayer";
            public const string OdooStockValuationUsage = "OdooStockValuationUsage";
            public const string OdooImportCharge = "OdooImportCharge";

            // Same Odoo query as OdooImportCharge, with the balance negated. Import charges for
            // Tool post as credits while FG posts as debits on the same GL (65600), so the sign is
            // a per-row property. A second source type keeps that explicit without a schema change.
            public const string OdooImportChargeNeg = "OdooImportChargeNeg";
            public const string OdooStockValuationBeginningBalance = "OdooStockValuationBeginningBalance";
            public const string OdooStockValuationProductCode = "OdooStockValuationProductCode";

            // Weekly GL actual straight from account.move.line, matched by account code — used by
            // 5.1, which needs per-week figures the monthly ExpenseGlAccountCode path (sourced from
            // TrnExpense, which has no week dimension) cannot provide. Reads raw Odoo, so it does
            // NOT reflect Accounting's corrections or the Expenses freeze.
            public const string OdooMoveLineAccountCode = "OdooMoveLineAccountCode";
        }

        internal static readonly string[] PdPlanActualSourceOptions =
        {
            PdPlanActualSourceType.OdooInvoiceLineNamePrefix,
            PdPlanActualSourceType.OdooMrpProduction,
            PdPlanActualSourceType.OdooMrpProductionLogNote,
            PdPlanActualSourceType.OdooMrpRawMaterial,
            PdPlanActualSourceType.ExpenseGlGroup,
            PdPlanActualSourceType.ExpenseGlAccountCode,
            PdPlanActualSourceType.OdooStockValuationLayer,
            PdPlanActualSourceType.OdooStockValuationUsage,
            PdPlanActualSourceType.OdooImportCharge,
            PdPlanActualSourceType.OdooImportChargeNeg,
            PdPlanActualSourceType.OdooStockValuationBeginningBalance,
            PdPlanActualSourceType.OdooStockValuationProductCode,
            PdPlanActualSourceType.OdooMoveLineAccountCode
        };

        // Baht sources whose value is already a positive cost/purchase figure and must not be
        // negated — every other Baht-unit source (e.g. Sale Forecast's accounting-credit Balance)
        // keeps the existing -balance flip. See SyncPdPlanActual.cs's main sync loop.
        internal static readonly string[] PdPlanActualNonNegatedBahtSources =
        {
            PdPlanActualSourceType.OdooStockValuationLayer,
            PdPlanActualSourceType.OdooStockValuationUsage,
            PdPlanActualSourceType.OdooImportCharge,
            PdPlanActualSourceType.OdooStockValuationBeginningBalance,
            PdPlanActualSourceType.OdooStockValuationProductCode,
            PdPlanActualSourceType.OdooMoveLineAccountCode
        };

    }
}

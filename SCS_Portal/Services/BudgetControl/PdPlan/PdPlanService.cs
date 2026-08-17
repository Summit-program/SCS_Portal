using SCS_Portal.Data;
using SCS_Portal.Services.BudgetControl.Expenses;
using SCS_Portal.Services.BudgetControl.GlAccount;
using SCS_Portal.Services.BudgetControl.DeptScope;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    /// <summary>
    /// The Sale &amp; PD Plan worksheet — both its structure (categories, items, rows and their
    /// Odoo wiring) and the figures on it (TrnBudgetMonth / TrnBudgetWeek and their versions).
    /// </summary>
    /// <remarks>
    /// Structure and figures are one service because deleting an item has to delete its figures
    /// in the same transaction, and the structure screens read the same row config the worksheet
    /// renders from. Two services here would mean two writers on TrnBudgetMonth/Week and a call
    /// in both directions — the same trap the Expense Plan / Expense Revision split would have
    /// been.
    /// </remarks>
    public partial class PdPlanService : IPdPlanService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IEmployeeLookupService _employeeLookup;
        private readonly IGlAccountService _glAccountService;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;

        // PD Plan's GL Code mapping rows read the company-wide expenses table, and every screen
        // scopes itself to the caller's department first.
        private readonly IExpensesService _expenses;
        private readonly IBudgetScopeService _scope;

        // ยังพึ่ง ApplicationDBContext ตรงๆ จุดเดียว: GetPdPlanEditDepartmentsAsync ที่ต้องการ
        // รายชื่อแผนกทั้งบริษัทมาเติม dropdown ของ worksheet — IEmployeeLookupService ยังไม่
        // รองรับ เป็น known deviation จาก STD ห้ามเพิ่มจุดใหม่โดยไม่ปรึกษาก่อน
        private readonly ApplicationDBContext _tigercontext;

        public PdPlanService(
            S1DigitalizeDBContext s1context,
            ApplicationDBContext tigercontext,
            IEmployeeLookupService employeeLookup,
            IGlAccountService glAccountService,
            IExpensesService expenses,
            IBudgetScopeService scope,
            IConfiguration config,
            IHttpClientFactory httpClientFactory)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
            _employeeLookup = employeeLookup;
            _glAccountService = glAccountService;
            _expenses = expenses;
            _scope = scope;
            _config = config;
            _httpClientFactory = httpClientFactory;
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

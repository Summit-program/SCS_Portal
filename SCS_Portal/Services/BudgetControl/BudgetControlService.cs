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

        public BudgetControlService(S1DigitalizeDBContext s1context, IEmployeeLookupService employeeLookup, IGlAccountService glAccountService, IConfiguration config, IHttpClientFactory httpClientFactory)
        {
            _s1context = s1context;
            _employeeLookup = employeeLookup;
            _glAccountService = glAccountService;
            _config = config;
            _httpClientFactory = httpClientFactory;
        }

        // Builds an unauthenticated Odoo RPC client (callers authenticate).
        // Mirrors GlAccountService.BuildClient(); used by the expense-actual preview flow.
        private OdooRpcClient BuildOdooClient()
        {
            var http = _httpClientFactory.CreateClient("Odoo");
            var baseUrl = _config["Odoo:BaseUrl"] ?? throw new InvalidOperationException("Odoo:BaseUrl not configured");
            return new OdooRpcClient(http, baseUrl);
        }

        // Man / Man-Plan-OT are a headcount, not a running total: the month carries the figure
        // of its LAST week that reports one (a dept staffed 52,52,52,53 ends the month at 53,
        // not 209). Hrs/Baht are the opposite — those really do sum across the weeks. Both
        // SyncMonthPlanFromWeeksAsync and SyncMonthActualFromWeeksAsync roll up through here.
        private static int LastWeekHeadcount(IEnumerable<TrnOTWeekModel> weeks, Func<TrnOTWeekModel, int?> pick)
            => weeks.Where(w => (pick(w) ?? 0) != 0)
                    .OrderBy(w => w.ot_week_no)
                    .Select(pick)
                    .LastOrDefault() ?? 0;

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
            public const string ExpenseGlGroup = "ExpenseGlGroup";
            public const string ExpenseGlAccountCode = "ExpenseGlAccountCode";
            public const string OdooStockValuationLayer = "OdooStockValuationLayer";
            public const string OdooImportChargeFg = "OdooImportChargeFg";
            public const string OdooStockValuationBeginningBalance = "OdooStockValuationBeginningBalance";
            public const string OdooStockValuationProductCode = "OdooStockValuationProductCode";
        }

        internal static readonly string[] PdPlanActualSourceOptions =
        {
            PdPlanActualSourceType.OdooInvoiceLineNamePrefix,
            PdPlanActualSourceType.OdooMrpProduction,
            PdPlanActualSourceType.ExpenseGlGroup,
            PdPlanActualSourceType.ExpenseGlAccountCode,
            PdPlanActualSourceType.OdooStockValuationLayer,
            PdPlanActualSourceType.OdooImportChargeFg,
            PdPlanActualSourceType.OdooStockValuationBeginningBalance,
            PdPlanActualSourceType.OdooStockValuationProductCode
        };

        // Baht sources whose value is already a positive cost/purchase figure and must not be
        // negated — every other Baht-unit source (e.g. Sale Forecast's accounting-credit Balance)
        // keeps the existing -balance flip. See SyncPdPlanActual.cs's main sync loop.
        internal static readonly string[] PdPlanActualNonNegatedBahtSources =
        {
            PdPlanActualSourceType.OdooStockValuationLayer,
            PdPlanActualSourceType.OdooImportChargeFg,
            PdPlanActualSourceType.OdooStockValuationBeginningBalance,
            PdPlanActualSourceType.OdooStockValuationProductCode
        };

    }
}

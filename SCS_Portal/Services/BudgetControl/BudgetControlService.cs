using System.Text.Json;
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

        public BudgetControlService(S1DigitalizeDBContext s1context, IEmployeeLookupService employeeLookup, IGlAccountService glAccountService, IConfiguration config, IHttpClientFactory httpClientFactory, IMemoryCache cache)
        {
            _s1context = s1context;
            _employeeLookup = employeeLookup;
            _glAccountService = glAccountService;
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

        private static readonly JsonSerializerOptions BudgetItemRowsJsonOptions =
            new(JsonSerializerDefaults.Web);

        internal static List<BudgetItemRowConfig> ParseBudgetItemRows(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<BudgetItemRowConfig>();
            try
            {
                return JsonSerializer.Deserialize<List<BudgetItemRowConfig>>(json, BudgetItemRowsJsonOptions)
                    ?? new List<BudgetItemRowConfig>();
            }
            catch (JsonException)
            {
                return new List<BudgetItemRowConfig>();
            }
        }

        internal static string SerializeBudgetItemRows(List<BudgetItemRowConfig> rows)
            => JsonSerializer.Serialize(rows, BudgetItemRowsJsonOptions);
    }
}
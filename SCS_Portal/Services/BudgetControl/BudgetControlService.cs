using SCS_Portal.Data;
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
    }
}
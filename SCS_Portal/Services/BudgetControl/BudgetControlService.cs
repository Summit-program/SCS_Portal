using SCS_Portal.Data;
using SCS_Portal.Services.Odoo;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService : IBudgetControlService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;
        private readonly IGlAccountService _glAccountService;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;

        public BudgetControlService(
            S1DigitalizeDBContext s1context,
            ApplicationDBContext tigercontext,
            IGlAccountService glAccountService,
            IConfiguration config,
            IHttpClientFactory httpClientFactory)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
            _glAccountService = glAccountService;
            _config = config;
            _httpClientFactory = httpClientFactory;
        }
        private OdooRpcClient BuildOdooClient()
        {
            var http = _httpClientFactory.CreateClient("Odoo");

            var baseUrl = _config["Odoo:BaseUrl"]
                ?? throw new InvalidOperationException("Odoo:BaseUrl not configured");

            return new OdooRpcClient(http, baseUrl);
        }
    }
}
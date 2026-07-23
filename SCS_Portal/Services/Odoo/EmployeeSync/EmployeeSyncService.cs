using SCS_Portal.Data;

namespace SCS_Portal.Services.Odoo.EmployeeSync
{
    public partial class EmployeeSyncService : IEmployeeSyncService
    {
        private readonly IHttpClientFactory _http;
        private readonly IConfiguration _config;
        private readonly ApplicationDBContext _tiger;

        public EmployeeSyncService(IHttpClientFactory http, IConfiguration config, ApplicationDBContext tiger)
        {
            _http = http;
            _config = config;
            _tiger = tiger;
        }

        private OdooRpcClient CreateRpc()
            => new OdooRpcClient(_http.CreateClient("Odoo"), _config["Odoo:BaseUrl"]!.TrimEnd('/'));
    }
}

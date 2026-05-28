using Microsoft.Extensions.Caching.Memory;
using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.StockCount.StockCountFG
{
    public partial class StockCountFGService : IStockCountFGService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;
        private readonly IDataTableService _dataTableService;
        private readonly IEmployeeLookupService _employeeLookup;

        public StockCountFGService(
            S1DigitalizeDBContext s1context,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            IMemoryCache cache,
            IDataTableService dataTableService,
            IEmployeeLookupService employeeLookup)
        {
            _s1context = s1context;
            _config = config;
            _httpClientFactory = httpClientFactory;
            _cache = cache;
            _dataTableService = dataTableService;
            _employeeLookup = employeeLookup;
        }
    }
}

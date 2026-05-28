using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.StockCount.StockCountWip
{
    public partial class StockCountWipService : IStockCountWipService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IDataTableService _dataTableService;
        private readonly IEmployeeLookupService _employeeLookup;

        public StockCountWipService(S1DigitalizeDBContext s1context, IDataTableService dataTableService, IEmployeeLookupService employeeLookup)
        {
            _s1context = s1context;
            _dataTableService = dataTableService;
            _employeeLookup = employeeLookup;
        }
    }
}

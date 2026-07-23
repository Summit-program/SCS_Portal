using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.RPA_CS
{
    public partial class RpaCSPromptService : IRpaCSPromptService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IDataTableService _dataTableService;
        private readonly IEmployeeLookupService _employeeLookup;

        public RpaCSPromptService(S1DigitalizeDBContext s1context, IDataTableService dataTableService, IEmployeeLookupService employeeLookup)
        {
            _s1context = s1context;
            _dataTableService = dataTableService;
            _employeeLookup = employeeLookup;
        }
    }
}

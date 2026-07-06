using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService : IBudgetControlService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IEmployeeLookupService _employeeLookup;
        private readonly IGlAccountService _glAccountService;

        public BudgetControlService(S1DigitalizeDBContext s1context, IEmployeeLookupService employeeLookup, IGlAccountService glAccountService)
        {
            _s1context = s1context;
            _employeeLookup = employeeLookup;
            _glAccountService = glAccountService;
        }
    }
}
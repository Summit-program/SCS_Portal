using SCS_Portal.Data;

namespace SCS_Portal.Services.BudgetControl
{
    public partial class BudgetControlService : IBudgetControlService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;
        private readonly IGlAccountService _glAccountService;

        public BudgetControlService(S1DigitalizeDBContext s1context,ApplicationDBContext tigercontext,IGlAccountService glAccountService)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
            _glAccountService = glAccountService;
        }
    }
}
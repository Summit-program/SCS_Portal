using SCS_Portal.Data;
using SCS_Portal.Services.BudgetControl.DeptScope;

namespace SCS_Portal.Services.BudgetControl.History
{
    public partial class BudgetHistoryService : IBudgetHistoryService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IBudgetScopeService _scope;

        public BudgetHistoryService(S1DigitalizeDBContext s1context, IBudgetScopeService scope)
        {
            _s1context = s1context;
            _scope = scope;
        }
    }
}

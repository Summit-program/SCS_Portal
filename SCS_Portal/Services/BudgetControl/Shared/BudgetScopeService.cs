using SCS_Portal.Data;

namespace SCS_Portal.Services.BudgetControl.Shared
{
    public partial class BudgetScopeService : IBudgetScopeService
    {
        private readonly ApplicationDBContext _tigercontext;

        public BudgetScopeService(ApplicationDBContext tigercontext)
        {
            _tigercontext = tigercontext;
        }
    }
}

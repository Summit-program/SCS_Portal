using SCS_Portal.Data;
using SCS_Portal.Services.BudgetControl.PdPlan;

namespace SCS_Portal.Services.BudgetControl.Executive
{
    public partial class ExecutiveSummaryService : IExecutiveSummaryService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IPdPlanService _pdPlan;

        public ExecutiveSummaryService(S1DigitalizeDBContext s1context, IPdPlanService pdPlan)
        {
            _s1context = s1context;
            _pdPlan = pdPlan;
        }
    }
}

using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.Gl
{
    public partial class GlService
    {
        public async Task<List<string>> GetAccountCodesAsync()
        {
            return await _s1context.MasMapGlDept
                .AsNoTracking()
                .Select(m => m.account_code)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();
        }
    }
}

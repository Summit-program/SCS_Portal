using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.PMCheckSheet
{
    public partial class PMCheckSheetService
    {
        // Distinct departments that actually have machines in the shared work-center master —
        // feeds every dept dropdown (Entry, Summary filter, Manage Check Items). Not hardcoded,
        // so a department appears as soon as its first machine exists in MasMapWorkCenter.
        public async Task<List<string>> GetDepartmentsAsync()
        {
            var depts = await _s1context.MasMapWorkCenter.AsNoTracking()
                .Select(m => m.map_work_center_dept)
                .Distinct()
                .ToListAsync();

            return depts.OrderBy(d => d).Select(d => d.ToString()).ToList();
        }
    }
}

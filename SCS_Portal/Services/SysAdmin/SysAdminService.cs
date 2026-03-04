using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;

namespace SCS_Portal.Services.SysAdmin
{
    public partial class SysAdminService : ISysAdminService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;

        public SysAdminService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
        }

        private async Task<string> GetEmployeeNameAsync(string employee_id)
        {
            var person = await _tigercontext.PNT_Person
                .Where(p => p.PersonCode == employee_id)
                .Select(p => new { p.FnameE, p.LnameE })
                .FirstOrDefaultAsync();
            return person != null ? $"{person.FnameE} {person.LnameE}".Trim() : employee_id;
        }
    }
}

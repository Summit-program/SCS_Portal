using SCS_Portal.Data;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.Home
{
    public partial class HomeService : IHomeService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;

        public HomeService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
        }

        private async Task<string> GetEmployeeNameAsync(string empId)
        {
            var person = await _tigercontext.PNT_Person
                .Where(p => p.PersonCode == empId)
                .Select(p => new { p.FnameE, p.LnameE })
                .FirstOrDefaultAsync();
            return person != null ? $"{person.FnameE} {person.LnameE}".Trim() : empId;
        }
    }
}

using System.Collections.Generic;
using System.Threading.Tasks;

namespace SCS_Portal.Services.BudgetControl
{
    public interface IGlAccountService
    {
        Task<(string? name, string? nameTh)> GetAccountNameAsync(string code);

        Task<Dictionary<string, (string? name, string? nameTh)>> GetAccountNamesAsync(IEnumerable<string> codes);
    }
}
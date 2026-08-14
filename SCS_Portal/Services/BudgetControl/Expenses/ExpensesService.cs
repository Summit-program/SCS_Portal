using Microsoft.Extensions.Caching.Memory;
using SCS_Portal.Data;
using SCS_Portal.Services.BudgetControl.GlAccount;
using SCS_Portal.Services.BudgetControl.DeptScope;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public partial class ExpensesService : IExpensesService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IEmployeeLookupService _employeeLookup;
        private readonly IGlAccountService _glAccountService;
        private readonly IBudgetScopeService _scope;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;

        // ยังพึ่ง ApplicationDBContext ตรงๆ จุดเดียว: GetExpensesPageDataAsync ที่ต้องการ
        // รายชื่อแผนกทั้งบริษัทมาเติม dropdown — IEmployeeLookupService ยังไม่รองรับ
        // เป็น known deviation จาก STD ห้ามเพิ่มจุดใหม่โดยไม่ปรึกษาก่อน
        private readonly ApplicationDBContext _tigercontext;

        public ExpensesService(
            S1DigitalizeDBContext s1context,
            ApplicationDBContext tigercontext,
            IEmployeeLookupService employeeLookup,
            IGlAccountService glAccountService,
            IBudgetScopeService scope,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            IMemoryCache cache)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
            _employeeLookup = employeeLookup;
            _glAccountService = glAccountService;
            _scope = scope;
            _config = config;
            _httpClientFactory = httpClientFactory;
            _cache = cache;
        }
    }
}

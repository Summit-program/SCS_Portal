using SCS_Portal.Data;
using SCS_Portal.Services.BudgetControl.GlAccount;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.BudgetControl.Gl
{
    public partial class GlService : IGlService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly IEmployeeLookupService _employeeLookup;
        private readonly IGlAccountService _glAccountService;

        // ยังพึ่ง ApplicationDBContext ตรงๆ เพราะหน้า GL Management ต้องการรายชื่อแผนก
        // ทั้งบริษัท (deptCode -> deptName) ซึ่ง IEmployeeLookupService ยังไม่รองรับ —
        // เป็น known deviation จาก STD ที่ตั้งใจ defer ไว้ก่อน ใช้แค่ 2 จุดในโฟลเดอร์นี้
        // (GetGlDeptMappingsAsync, GetTigerDepartmentsAsync) ห้ามเพิ่มจุดใหม่โดยไม่ปรึกษา
        private readonly ApplicationDBContext _tigercontext;

        public GlService(
            S1DigitalizeDBContext s1context,
            ApplicationDBContext tigercontext,
            IEmployeeLookupService employeeLookup,
            IGlAccountService glAccountService)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
            _employeeLookup = employeeLookup;
            _glAccountService = glAccountService;
        }

        // หน้า GLManagement บังคับให้พิมพ์ได้เฉพาะตัวเลขอยู่แล้ว แต่ JS ข้ามได้ (DevTools/Postman)
        // จึงกันซ้ำอีกชั้นตรงนี้ — account code เป็นเลข GL ล้วน ไม่เกิน 10 หลัก
        private static bool IsValidAccountCode(string? accountCode)
        {
            var code = (accountCode ?? string.Empty).Trim();
            return code.Length is > 0 and <= 10 && code.All(char.IsAsciiDigit);
        }

        private const string InvalidAccountCodeMessage = "Account Code must contain numbers only (up to 10 digits).";

        // Tiger carries a placeholder department row whose code and both names are a single "-"
        // (the GL Management dropdown renders it as "- - -"). It is not a department, but it is
        // non-empty and sorts ahead of every real code, so a plain dropdown preselects it and a
        // mapping silently lands on it. Keep it out of the list and reject it on the way in.
        private const string PlaceholderDeptCode = "-";

        private const string DeptRequiredMessage = "Department is required.";

        private static bool IsValidDeptCode(string? deptCmb2Code)
        {
            var code = (deptCmb2Code ?? string.Empty).Trim();
            return code.Length > 0 && code != PlaceholderDeptCode;
        }
    }
}

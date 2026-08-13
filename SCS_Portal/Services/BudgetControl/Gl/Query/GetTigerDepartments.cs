using SCS_Portal.Services.BudgetControl.Shared;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.Gl
{
    public partial class GlService
    {
        // ยังพึ่ง ApplicationDBContext ตรงๆ เพราะต้องการ deptCode->deptName
        // mapping ทั้งบริษัท ซึ่ง IEmployeeLookupService ยังไม่รองรับ — เป็น known
        // deviation จาก STD ที่ตั้งใจ defer ไว้ก่อน
        public async Task<List<DeptDto>> GetTigerDepartmentsAsync()
        {
            return await _tigercontext.PNM_Dept
                .AsNoTracking()
                .Where(d => d.deptCode != null && d.deptCode != "" && d.deptCode != PlaceholderDeptCode)
                .OrderBy(d => d.deptCode)
                .Select(d => new DeptDto
                {
                    DeptCode = d.deptCode!,
                    DeptName = d.deptName ?? d.deptCode!,
                    // Cmb2NameE ว่างในหลายแผนก — fallback ชื่อไทยแทนที่จะโชว์ช่องว่าง
                    DeptNameE = string.IsNullOrWhiteSpace(d.deptNameE)
                                  ? (d.deptName ?? d.deptCode!)
                                  : d.deptNameE
                })
                .ToListAsync();
        }
    }
}

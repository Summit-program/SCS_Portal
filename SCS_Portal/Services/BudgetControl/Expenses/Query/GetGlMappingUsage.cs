using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SCS_Portal.Services.BudgetControl.Expenses
{
    public class GlMappingUsageParams
    {
        /// ตรวจทั้ง account code (ทุกแผนก) — ใช้ตอนปิดจากโหมด All Departments
        public string? AccountCode { get; set; }

        /// ตรวจ mapping ใบเดียว (account code + แผนก) — ใช้ตอนปิดรายแผนก
        public int? MapGlDeptId { get; set; }

        /// ปีที่ตรวจ (ไม่ส่ง = ปีปัจจุบัน)
        public int? Year { get; set; }
    }

    public class GlMappingUsageResponse
    {
        public int Year { get; set; }

        /// จำนวนแถว TrnExpense ที่มีตัวเลข (plan หรือ actual ไม่เป็นศูนย์)
        public int ExpenseCount { get; set; }

        public decimal TotalPlan { get; set; }
        public decimal TotalActual { get; set; }

        public bool HasData => ExpenseCount > 0;
    }

    public partial class ExpensesService
    {
        // ใช้เตือนก่อนปิด GL: ปิดแล้ว mapping จะหลุดจาก GetExpensesTable / GetExpensePlan /
        // GetAccountCodesTable ทันที (ทุกที่กรอง map_gl_dept_isactive) ตัวเลขที่คีย์ไว้จะหายจากหน้าจอ
        // ทั้งที่ข้อมูลยังอยู่ใน DB — เป็นอาการที่ตามหาต้นเหตุยาก เลยให้หน้าเว็บถามก่อน
        public async Task<GlMappingUsageResponse> GetGlMappingUsageAsync(GlMappingUsageParams p)
        {
            var year = p.Year ?? DateTime.Now.Year;
            var response = new GlMappingUsageResponse { Year = year };

            if (!p.MapGlDeptId.HasValue && string.IsNullOrWhiteSpace(p.AccountCode))
                return response;

            var query = _s1context.TrnExpenses
                .AsNoTracking()
                .Where(e => e.expense_year == year && e.expense_isactive)
                .Where(e => e.expense_plan != 0 || e.expense_actual != 0);

            if (p.MapGlDeptId.HasValue)
            {
                query = query.Where(e => e.map_gl_dept_id == p.MapGlDeptId.Value);
            }
            else
            {
                query = query.Where(e => e.MapGlDept != null && e.MapGlDept.account_code == p.AccountCode);
            }

            // แยกเป็น aggregate ตรงๆ แทน GroupBy(e => 1) — ยิงแค่ตอนเปิด dialog ปิด/ลบ GL
            // เท่านั้น ไม่ใช่ hot path และถ้าไม่มีข้อมูลก็จบที่ query เดียว
            response.ExpenseCount = await query.CountAsync();

            if (response.ExpenseCount > 0)
            {
                response.TotalPlan = await query.SumAsync(e => e.expense_plan);
                response.TotalActual = await query.SumAsync(e => e.expense_actual);
            }

            return response;
        }
    }
}

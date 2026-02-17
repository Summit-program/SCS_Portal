using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.ScrapRecorder
{
    public partial class ScrapRecorderService
    {
        public async Task<(bool success, string message)> UpdateScrapReasonAsync(int id, string name, string dept, string category, string employee_id)
        {
            var entry = await _s1context.MasScrapReason.FindAsync(id);
            if (entry == null) return (false, "ไม่พบข้อมูล");

            var employeeName = await GetEmployeeNameAsync(employee_id);

            entry.scrap_reason_name = name;
            entry.scrap_reason_dept = Enum.Parse<scrap_dept>(dept);
            entry.scrap_reason_category = Enum.Parse<scrap_category>(category);
            entry.modified_by = employeeName;
            entry.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "อัปเดตข้อมูลสำเร็จ");
        }
    }
}

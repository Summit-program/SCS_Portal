using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.ScrapRecorder
{
    public partial class ScrapRecorderService
    {
        public async Task<(bool success, string message)> UpdateMachineAsync(int id, string machine, string dept, string employee_id)
        {
            var entry = await _s1context.MasMapWorkCenter.FindAsync(id);
            if (entry == null) return (false, "ไม่พบข้อมูล");

            var employeeName = await GetEmployeeNameAsync(employee_id);

            entry.map_work_center_machine = machine;
            entry.map_work_center_dept = Enum.Parse<scrap_dept>(dept);
            entry.modified_by = employeeName;
            entry.modified_date = DateTimeHelper.NowUnspecified;

            await _s1context.SaveChangesAsync();
            return (true, "อัปเดตข้อมูลสำเร็จ");
        }
    }
}

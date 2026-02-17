using SCS_Portal.Constants;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Services.ScrapRecorder
{
    public partial class ScrapRecorderService
    {
        public async Task<(bool success, string message)> CreateScrapReasonAsync(string name, string dept, string category, string employee_id)
        {
            var employeeName = await GetEmployeeNameAsync(employee_id);

            var entry = new MasScrapReasonModel
            {
                scrap_reason_name = name,
                scrap_reason_dept = Enum.Parse<scrap_dept>(dept),
                scrap_reason_category = Enum.Parse<scrap_category>(category),
                created_by = employeeName,
                created_date = DateTimeHelper.NowUnspecified
            };

            _s1context.MasScrapReason.Add(entry);
            await _s1context.SaveChangesAsync();
            return (true, "เพิ่มข้อมูลสำเร็จ");
        }
    }
}

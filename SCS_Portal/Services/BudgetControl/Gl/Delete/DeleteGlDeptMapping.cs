using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.BudgetControl.Gl
{
    public class DeleteMappingRequest
    {
        public int MapGlDeptId { get; set; }
    }

    public partial class GlService
    {
        public async Task<(bool success, string message)> DeleteGlDeptMappingAsync(int id, string employeeId)
        {
            try
            {
                var mapping = await _s1context.MasMapGlDept
                    .FirstOrDefaultAsync(m => m.map_gl_dept_id == id);

                if (mapping == null)
                    return (false, "Mapping not found.");

                _s1context.MasMapGlDept.Remove(mapping);
                await _s1context.SaveChangesAsync();

                return (true, "Mapping deleted successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

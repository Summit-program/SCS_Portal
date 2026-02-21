using SCS_Portal.Services.SharedServices;

namespace SCS_Portal.Services.ServiceInterfaces
{
    public interface IDataTableService
    {
        List<T> ApplyPagination<T>(IQueryable<T> query, int page, int pageSize) where T : class;
        DataTableResult<T> Query<T>(IQueryable<T> query, int page, int pageSize, string? sortCol = null, string? sortDir = "desc") where T : class;
    }
}

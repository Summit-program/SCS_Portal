namespace SCS_Portal.Services.ServiceInterfaces
{
    public interface IDataTableService
    {
        List<T> ApplyPagination<T>(IQueryable<T> query, int page, int pageSize) where T : class;
    }
}

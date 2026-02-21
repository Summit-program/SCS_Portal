using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.SharedServices
{
    public class DataTableResult<T>
    {
        public bool Success { get; set; } = true;
        public List<T> Data { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
        public string? SortCol { get; set; }
        public string? SortDir { get; set; }
    }

    public class DataTableService : IDataTableService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private static bool? _useLegacyPagination = null;

        public DataTableService(S1DigitalizeDBContext s1context)
        {
            _s1context = s1context;
        }

        public DataTableResult<T> Query<T>(IQueryable<T> query, int page, int pageSize, string? sortCol = null, string? sortDir = "desc") where T : class
        {
            var totalCount = query.Count();

            if (!string.IsNullOrWhiteSpace(sortCol))
            {
                query = ApplyDynamicSorting(query, sortCol, sortDir ?? "desc");
            }

            var data = ApplyPagination(query, page, pageSize);

            return new DataTableResult<T>
            {
                Success = true,
                Data = data,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                SortCol = sortCol,
                SortDir = sortDir
            };
        }

        private IQueryable<T> ApplyDynamicSorting<T>(IQueryable<T> query, string sortCol, string sortDir)
        {
            var property = typeof(T).GetProperties()
                .FirstOrDefault(p => p.Name.Equals(sortCol, StringComparison.OrdinalIgnoreCase));
            if (property == null) return query;

            var param = Expression.Parameter(typeof(T), "x");
            var access = Expression.Property(param, property);
            var lambda = Expression.Lambda(access, param);

            string method = sortDir?.ToLower() == "asc" ? "OrderBy" : "OrderByDescending";
            var result = Expression.Call(typeof(Queryable), method,
                new[] { typeof(T), property.PropertyType }, query.Expression, Expression.Quote(lambda));
            return query.Provider.CreateQuery<T>(result);
        }

        public List<T> ApplyPagination<T>(IQueryable<T> query, int page, int pageSize) where T : class
        {
            // Check SQL Server version only once
            if (_useLegacyPagination == null)
            {
                try
                {
                    var versionQuery = _s1context.Database.SqlQueryRaw<string>(
                        "SELECT CAST(SERVERPROPERTY('ProductVersion') AS NVARCHAR(128)) AS Value");
                    var serverVersion = versionQuery.FirstOrDefault();

                    if (serverVersion != null)
                    {
                        var majorVersion = int.Parse(serverVersion.Split('.')[0]);
                        // SQL Server 2012 = version 11, supports OFFSET-FETCH
                        _useLegacyPagination = majorVersion < 11;
                    }
                    else
                    {
                        _useLegacyPagination = true;
                    }
                }
                catch
                {
                    _useLegacyPagination = true;
                }
            }

            if (_useLegacyPagination == true)
            {
                // SQL Server 2008 or earlier - load to memory then paginate
                return query.ToList()
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();
            }
            else
            {
                // SQL Server 2012+ - use standard OFFSET-FETCH
                return query
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();
            }
        }
    }
}

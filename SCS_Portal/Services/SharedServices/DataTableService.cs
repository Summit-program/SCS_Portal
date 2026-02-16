using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.SharedServices
{
    public class DataTableService : IDataTableService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private static bool? _useLegacyPagination = null;

        public DataTableService(S1DigitalizeDBContext s1context)
        {
            _s1context = s1context;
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

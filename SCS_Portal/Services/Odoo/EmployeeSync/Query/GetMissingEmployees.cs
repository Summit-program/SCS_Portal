using Microsoft.EntityFrameworkCore;
using SCS_Portal.Helpers;

namespace SCS_Portal.Services.Odoo.EmployeeSync
{
    // An active Tiger employee that has no active Odoo hr.employee — i.e. one we will create.
    // Fields mirror the Odoo hr.employee create payload.
    public sealed class EmployeeCreateDto
    {
        public string EmpCode { get; set; } = "";          // -> ssnid (match key)
        public string Name { get; set; } = "";             // -> name
        public string? IdentificationId { get; set; }      // -> identification_id
        public string? Birthday { get; set; }              // -> birthday (yyyy-MM-dd)
        public string? Gender { get; set; }                // -> gender ("male" / "female")
        public string? DeptCode { get; set; }              // -> department_id (matched on Odoo hr.department.x_studio_short_name), stripped short code e.g. "IT"

        // Populated by the preview only: the full JSON-RPC envelope (jsonrpc/method/id/params) that synchronize
        // would POST to /web/dataset/call_kw to create this employee, with department_id already resolved.
        // Null on the synchronize path.
        public object? OdooCreateRequest { get; set; }
    }

    // An active Odoo hr.employee whose emp code is NOT in Tiger's active set — i.e. one we will archive.
    public sealed class OdooEmpRef
    {
        public int OdooId { get; set; }                    // hr.employee id (for the archive write)
        public string EmpCode { get; set; } = "";          // ssnid
        public string Name { get; set; } = "";
    }

    public sealed class EmployeeSyncPreview
    {
        public int TigerActiveCount { get; set; }
        public int OdooActiveCount { get; set; }
        public int CreateCount { get; set; }
        public int ArchiveCount { get; set; }
        public List<EmployeeCreateDto> ToCreate { get; set; } = new();   // active in Tiger, missing/inactive in Odoo
        public List<OdooEmpRef> ToArchive { get; set; } = new();         // active in Odoo, not active in Tiger
    }

    public partial class EmployeeSyncService
    {
        public async Task<EmployeeSyncPreview> GetSyncPreviewAsync()
        {
            var rpc = CreateRpc();
            await rpc.AuthenticateAsync(_config["Odoo:Db"]!, _config["Odoo:Username"]!, _config["Odoo:Password"]!);
            var (toCreate, toArchive, tigerCount, odooCount) = await ComputeSyncAsync(rpc);

            // Attach the full JSON-RPC create envelope to each row (department_id resolved) so the preview shows
            // precisely what synchronize would POST. Uses the same helpers/builder as SynchronizeAsync — no drift.
            var odooDeptByShort = await LoadOdooDeptMapAsync(rpc);
            foreach (var emp in toCreate)
                emp.OdooCreateRequest = OdooRpcClient.BuildCreateRequest("hr.employee", BuildEmployeeCreateValues(emp, odooDeptByShort));

            return new EmployeeSyncPreview
            {
                TigerActiveCount = tigerCount,
                OdooActiveCount = odooCount,
                CreateCount = toCreate.Count,
                ArchiveCount = toArchive.Count,
                ToCreate = toCreate,
                ToArchive = toArchive
            };
        }

        // Shared by preview + create/archive. Matches Tiger PersonCode == Odoo ssnid and computes both
        // directions: create (active in Tiger, not active in Odoo) and archive (active in Odoo, not in Tiger).
        private async Task<(List<EmployeeCreateDto> toCreate, List<OdooEmpRef> toArchive, int tigerCount, int odooCount)> ComputeSyncAsync(OdooRpcClient rpc)
        {
            // ── Tiger side: active employees (excluding Directors, Cmb3ID=4) ──
            var tigerList = await (
                from p in _tiger.PNT_Person.AsNoTracking()
                where p.ChkDeletePerson && p.ResignStatus && p.Cmb3ID != 4
                join d in _tiger.PNM_Dept on p.deptID equals d.deptID into dj
                from d in dj.DefaultIfEmpty()
                select new { p.PersonCode, p.FnameE, p.LnameE, p.IdentityID, p.BirthDate, p.SexID, DeptCode = d.deptCode })
                .ToListAsync();

            var tigerByCode = new Dictionary<string, EmployeeCreateDto>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in tigerList)
            {
                var code = (t.PersonCode ?? "").Trim();
                if (code.Length == 0 || tigerByCode.ContainsKey(code)) continue;   // skip blank / duplicate codes
                var deptShort = DeptCodeHelper.Strip(t.DeptCode);
                tigerByCode[code] = new EmployeeCreateDto
                {
                    EmpCode = code,
                    Name = ((t.FnameE ?? "") + " " + (t.LnameE ?? "")).Trim(),
                    IdentificationId = string.IsNullOrWhiteSpace(t.IdentityID) ? null : t.IdentityID.Trim(),
                    Birthday = t.BirthDate?.ToString("yyyy-MM-dd"),
                    Gender = t.SexID == 1 ? "male" : t.SexID == 2 ? "female" : null,
                    DeptCode = deptShort.Length == 0 ? null : deptShort
                };
            }

            // ── Odoo side: active hr.employee (id, ssnid, name) ──
            var json = await rpc.SearchReadAsync("hr.employee",
                new object?[] { new object?[] { "active", "=", true } },
                new[] { "ssnid", "name" });

            var odooActiveCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var toArchive = new List<OdooEmpRef>();
            foreach (var e in json.EnumerateArray())
            {
                var code = OdooRpcClient.Str(e, "ssnid").Trim();
                if (code.Length == 0) continue;             // blank ssnid → can't match either way, leave alone
                odooActiveCodes.Add(code);

                // Active in Odoo but not in Tiger's active set → archive candidate.
                if (!tigerByCode.ContainsKey(code))
                    toArchive.Add(new OdooEmpRef
                    {
                        OdooId = e.GetProperty("id").GetInt32(),
                        EmpCode = code,
                        Name = OdooRpcClient.Str(e, "name")
                    });
            }

            // ── Create direction: active in Tiger, not active in Odoo ──
            var toCreate = tigerByCode
                .Where(kv => !odooActiveCodes.Contains(kv.Key))
                .Select(kv => kv.Value)
                .ToList();

            return (toCreate, toArchive, tigerByCode.Count, odooActiveCodes.Count);
        }
    }
}

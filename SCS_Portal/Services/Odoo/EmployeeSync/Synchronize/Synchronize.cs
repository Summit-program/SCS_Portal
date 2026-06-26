using System.Text.Json;

namespace SCS_Portal.Services.Odoo.EmployeeSync
{
    public sealed class CreatedEmployee
    {
        public int OdooId { get; set; }
        public string EmpCode { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public sealed class ArchivedEmployee
    {
        public int OdooId { get; set; }
        public string EmpCode { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public sealed class SyncFailure
    {
        public string Action { get; set; } = "";   // "create" | "archive"
        public string EmpCode { get; set; } = "";
        public string Name { get; set; } = "";
        public string Error { get; set; } = "";
    }

    public sealed class SyncResult
    {
        public int CreateAttempted { get; set; }
        public int CreatedCount { get; set; }
        public int ArchiveAttempted { get; set; }
        public int ArchivedCount { get; set; }
        public List<CreatedEmployee> CreatedEmployees { get; set; } = new();
        public List<ArchivedEmployee> ArchivedEmployees { get; set; } = new();
        public List<SyncFailure> Failures { get; set; } = new();
    }

    public partial class EmployeeSyncService
    {
        // One-shot the Windows scheduler calls (Sunday). Recomputes both directions itself — never trusts
        // a client-supplied list — then creates the missing employees and archives the stale ones on Odoo.
        // Each record is isolated in try/catch so one failure doesn't abort the rest.
        public async Task<SyncResult> SynchronizeAsync()
        {
            var rpc = CreateRpc();
            await rpc.AuthenticateAsync(_config["Odoo:Db"]!, _config["Odoo:Username"]!, _config["Odoo:Password"]!);
            var (toCreate, toArchive, _, _) = await ComputeSyncAsync(rpc);

            var result = new SyncResult
            {
                CreateAttempted = toCreate.Count,
                ArchiveAttempted = toArchive.Count
            };

            // ── Create: active in Tiger, missing/inactive in Odoo ──
            foreach (var emp in toCreate)
            {
                var values = new Dictionary<string, object?>
                {
                    ["name"] = emp.Name,
                    ["ssnid"] = emp.EmpCode,
                    ["company_id"] = 1
                };
                if (emp.IdentificationId != null) values["identification_id"] = emp.IdentificationId;
                if (emp.Birthday != null) values["birthday"] = emp.Birthday;
                if (emp.Gender != null) values["gender"] = emp.Gender;

                try
                {
                    var idEl = await rpc.CreateAsync("hr.employee", values);
                    result.CreatedCount++;
                    result.CreatedEmployees.Add(new CreatedEmployee
                    {
                        OdooId = idEl.ValueKind == JsonValueKind.Number ? idEl.GetInt32() : 0,
                        EmpCode = emp.EmpCode,
                        Name = emp.Name
                    });
                }
                catch (Exception ex)
                {
                    result.Failures.Add(new SyncFailure { Action = "create", EmpCode = emp.EmpCode, Name = emp.Name, Error = ex.Message });
                }
            }

            // ── Archive: active in Odoo, not active in Tiger ──
            foreach (var emp in toArchive)
            {
                try
                {
                    await rpc.WriteAsync("hr.employee", new[] { emp.OdooId }, new Dictionary<string, object?> { ["active"] = false });
                    result.ArchivedCount++;
                    result.ArchivedEmployees.Add(new ArchivedEmployee { OdooId = emp.OdooId, EmpCode = emp.EmpCode, Name = emp.Name });
                }
                catch (Exception ex)
                {
                    result.Failures.Add(new SyncFailure { Action = "archive", EmpCode = emp.EmpCode, Name = emp.Name, Error = ex.Message });
                }
            }

            return result;
        }
    }
}

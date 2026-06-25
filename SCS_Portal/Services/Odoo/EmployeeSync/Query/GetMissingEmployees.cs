using Microsoft.EntityFrameworkCore;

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
    }

    public sealed class MissingEmployeesResult
    {
        public int TigerActiveCount { get; set; }
        public int OdooActiveCount { get; set; }
        public int MissingCount { get; set; }
        public List<EmployeeCreateDto> Missing { get; set; } = new();
    }

    public partial class EmployeeSyncService
    {
        public async Task<MissingEmployeesResult> GetMissingEmployeesAsync()
        {
            var rpc = CreateRpc();
            await rpc.AuthenticateAsync(_config["Odoo:Db"]!, _config["Odoo:Username"]!, _config["Odoo:Password"]!);
            var (missing, tigerCount, odooCount) = await ComputeMissingAsync(rpc);

            return new MissingEmployeesResult
            {
                TigerActiveCount = tigerCount,
                OdooActiveCount = odooCount,
                MissingCount = missing.Count,
                Missing = missing
            };
        }

        // Shared by preview + create: active Tiger employees that aren't an active Odoo hr.employee
        // (matched on Tiger PersonCode == Odoo ssnid). Returns the create payloads + the two counts.
        private async Task<(List<EmployeeCreateDto> missing, int tigerCount, int odooCount)> ComputeMissingAsync(OdooRpcClient rpc)
        {
            // ── Tiger side: active employees (excluding Directors, Cmb3ID=4) ──
            var tigerList = await _tiger.PNT_Person
                .AsNoTracking()
                .Where(p => p.ChkDeletePerson && p.ResignStatus && p.Cmb3ID != 4)
                .Select(p => new { p.PersonCode, p.FnameE, p.LnameE, p.IdentityID, p.BirthDate, p.SexID })
                .ToListAsync();

            // ── Odoo side: emp codes that are currently active (ssnid of active hr.employee) ──
            var json = await rpc.SearchReadAsync("hr.employee",
                new object?[] { new object?[] { "active", "=", true } },
                new[] { "ssnid" });

            var odooActiveCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in json.EnumerateArray())
            {
                var code = OdooRpcClient.Str(e, "ssnid").Trim();
                if (code.Length > 0) odooActiveCodes.Add(code);
            }

            // ── Diff: active in Tiger, not active in Odoo ──
            var missing = new List<EmployeeCreateDto>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in tigerList)
            {
                var code = (t.PersonCode ?? "").Trim();
                if (code.Length == 0 || !seen.Add(code)) continue;   // skip blank / duplicate codes
                if (odooActiveCodes.Contains(code)) continue;        // already in Odoo

                missing.Add(new EmployeeCreateDto
                {
                    EmpCode = code,
                    Name = ((t.FnameE ?? "") + " " + (t.LnameE ?? "")).Trim(),
                    IdentificationId = string.IsNullOrWhiteSpace(t.IdentityID) ? null : t.IdentityID.Trim(),
                    Birthday = t.BirthDate?.ToString("yyyy-MM-dd"),
                    Gender = t.SexID == 1 ? "male" : t.SexID == 2 ? "female" : null
                });
            }

            return (missing, seen.Count, odooActiveCodes.Count);
        }
    }
}

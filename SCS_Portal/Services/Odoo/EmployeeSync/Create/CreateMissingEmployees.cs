namespace SCS_Portal.Services.Odoo.EmployeeSync
{
    public sealed class CreatedEmployee
    {
        public int OdooId { get; set; }
        public string EmpCode { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public sealed class FailedEmployee
    {
        public string EmpCode { get; set; } = "";
        public string Name { get; set; } = "";
        public string Error { get; set; } = "";
    }

    public sealed class CreateMissingResult
    {
        public int Attempted { get; set; }
        public int Created { get; set; }
        public List<CreatedEmployee> CreatedEmployees { get; set; } = new();
        public List<FailedEmployee> Failed { get; set; } = new();
    }

    public partial class EmployeeSyncService
    {
        // One-shot the Windows scheduler calls: recompute the missing list itself (never trusts a
        // client-supplied list), then create each one on Odoo hr.employee. One failure doesn't abort
        // the rest — failures are collected and reported.
        public async Task<CreateMissingResult> CreateMissingEmployeesAsync()
        {
            var rpc = CreateRpc();
            await rpc.AuthenticateAsync(_config["Odoo:Db"]!, _config["Odoo:Username"]!, _config["Odoo:Password"]!);
            var (missing, _, _) = await ComputeMissingAsync(rpc);

            var result = new CreateMissingResult { Attempted = missing.Count };

            foreach (var emp in missing)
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
                    result.Created++;
                    result.CreatedEmployees.Add(new CreatedEmployee
                    {
                        OdooId = idEl.ValueKind == System.Text.Json.JsonValueKind.Number ? idEl.GetInt32() : 0,
                        EmpCode = emp.EmpCode,
                        Name = emp.Name
                    });
                }
                catch (Exception ex)
                {
                    result.Failed.Add(new FailedEmployee
                    {
                        EmpCode = emp.EmpCode,
                        Name = emp.Name,
                        Error = ex.Message
                    });
                }
            }

            return result;
        }
    }
}

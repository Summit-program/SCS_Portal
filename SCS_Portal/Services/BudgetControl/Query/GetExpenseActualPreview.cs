using Microsoft.EntityFrameworkCore;
using SCS_Portal.Services.Odoo;
using System.Globalization;
using System.Text.Json;

namespace SCS_Portal.Services.BudgetControl
{
    public class ExpenseActualPreviewRow
    {
        public string AccountCode { get; set; } = string.Empty;
        public string AccountName { get; set; } = string.Empty;

        public int SourceAccountId { get; set; }

        public int SourceDeptId { get; set; }
        public string SourceDeptName { get; set; } = string.Empty;

        public string? DeptShortName { get; set; }

        public decimal SourceAmount { get; set; }
        public decimal ActualAmount { get; set; }

        public int? MapGlDeptId { get; set; }

        public bool IsMapped { get; set; }
        public string? MapMessage { get; set; }
    }

    public partial class BudgetControlService
    {
        // Accounts with no cost center in account.analytic.line — pulled from account.move.line
        // instead and fixed to a specific dept, rather than resolved per-line like normal rows are.
        // RequirePartner: some GLs (e.g. 63200) post lines with no partner_id at all, so the
        // partner_id != false filter would zero them out — only apply it where it's known to hold.
        private static readonly Dictionary<string, (string DeptShortName, bool RequirePartner)> MoveLineOnlyAccountConfig = new()
        {
            ["12100"] = ("PN", true),  // Planning
            ["12201"] = ("PN", true),  // Planning
            ["63200"] = ("GA", false), // General Affairs — no partner_id on its lines
            ["68001"] = ("AF", false), // Depreciation (5.2)
            ["68002"] = ("AF", false), // Depreciation (5.2)
            ["68003"] = ("AF", false), // Depreciation (5.2)
            ["68004"] = ("AF", false), // Depreciation (5.2)
            ["73001"] = ("AF", false), // Depreciation (5.3)
            ["73002"] = ("AF", false), // Depreciation (5.3)
            ["73003"] = ("AF", false), // Depreciation (5.3)
            ["73004"] = ("AF", false), // Depreciation (5.3)
            ["73005"] = ("AF", false), // Depreciation (5.3)
            ["73006"] = ("AF", false), // Depreciation (5.3)
            ["73100"] = ("AF", false), // Depreciation (5.3)
            ["74800"] = ("AF", false), // Other expenses (5.3, item 1011) — no cost center in Odoo
            ["51001"] = ("TC", false), // Tool used - Tool FM#3,4,5 — no cost center in Odoo
            ["51002"] = ("TC", false), // Tool used - Tool Supply — no cost center in Odoo
            ["51003"] = ("TC", false), // Tool used - Tool Accessory — no cost center in Odoo
            ["51008"] = ("TC", false), // Tool used — no cost center in Odoo, same as 51001/2/3
        };

        // Accounts that always attribute to a fixed dept regardless of the Odoo source dept
        // (e.g. BOI/NON SCS entries whose Odoo dept name doesn't resolve to any known short name).
        private static readonly string[] AccountsForcedToEn = { "62101" };

        public async Task<List<ExpenseActualPreviewRow>> PreviewExpenseActualAsync(int year, int month)
        {
            if (year <= 0 || month < 1 || month > 12)
            {
                return new List<ExpenseActualPreviewRow>();
            }

            var dateFrom = new DateTime(year, month, 1);
            var dateTo = new DateTime(year, month, DateTime.DaysInMonth(year, month));

            // MUST pin InvariantCulture: on a Thai-locale machine (th-TH) the default calendar is
            // ThaiBuddhistCalendar, so "yyyy-MM-dd" renders the Buddhist year (2026 -> 2569). Odoo
            // has no rows in year 2569, so the date filter silently matches nothing and every
            // Actual imports as 0. SyncPdPlanActual already pins InvariantCulture for the same reason.
            var dateFromText = dateFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var dateToText = dateTo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            var odoo = BuildOdooClient();

            await odoo.AuthenticateAsync(
                _config["Odoo:Db"] ?? throw new InvalidOperationException("Odoo:Db not configured"),
                _config["Odoo:Username"] ?? throw new InvalidOperationException("Odoo:Username not configured"),
                _config["Odoo:Password"] ?? throw new InvalidOperationException("Odoo:Password not configured")
            );

            var mapRows = await _s1context.MasMapGlDept
                .AsNoTracking()
                .Where(x => x.map_gl_dept_isactive)
                .Where(x => !string.IsNullOrWhiteSpace(x.account_code))
                .Select(x => new
                {
                    x.map_gl_dept_id,
                    account_code = x.account_code!.Trim(),
                    x.dept_cmb2code
                })
                .ToListAsync();
            if (mapRows.Count == 0)
            {
                return new List<ExpenseActualPreviewRow>();
            }

            var activeAccountCodes = mapRows
                .Select(x => NormalizeMapPart(x.account_code))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            var accountRecords = await odoo.SearchReadAsync(
                "account.account",
                new object[]
                {
                    new object[] { "code", "in", activeAccountCodes }
                },
                new[]
                {
                    "id",
                    "code",
                    "name"
                }
            );

            var accountIds = new List<int>();
            var moveLineOnlyAccounts = new Dictionary<string, (int Id, string Name)>();

            if (accountRecords.ValueKind == JsonValueKind.Array)
            {
                foreach (var record in accountRecords.EnumerateArray())
                {
                    var accountId = ReadInt(record, "id");
                    if (accountId <= 0)
                    {
                        continue;
                    }

                    var code = NormalizeMapPart(OdooRpcClient.Str(record, "code"));
                    if (MoveLineOnlyAccountConfig.ContainsKey(code))
                    {
                        moveLineOnlyAccounts[code] = (accountId, OdooRpcClient.Str(record, "name"));
                        continue; // handled separately via account.move.line below
                    }

                    accountIds.Add(accountId);
                }
            }
            accountIds = accountIds
                .Distinct()
                .ToList();

            if (accountIds.Count == 0)
            {
                return new List<ExpenseActualPreviewRow>();
            }


            var mapDict = mapRows
                .Select(x => new
                {
                    x.map_gl_dept_id,
                    AccountCode = NormalizeMapPart(x.account_code),
                    DeptShortName = ExtractDeptShortNameFromDeptCode(x.dept_cmb2code)
                })
                .Where(x => !string.IsNullOrWhiteSpace(x.AccountCode))
                .Where(x => !string.IsNullOrWhiteSpace(x.DeptShortName))
                .GroupBy(x => BuildMapKey(x.AccountCode, x.DeptShortName!))
                .ToDictionary(g => g.Key, g => g.First().map_gl_dept_id);

            var result = await odoo.ReadGroupAsync(
                "account.analytic.line",
                new object?[]
                {
                    new object[] { "date", ">=", dateFromText },
                    new object[] { "date", "<=", dateToText },
                    new object[] { "general_account_id", "in", accountIds }
                },
                new[]
                {
                    "amount:sum"
                },
                new[]
                {
                    "x_plan2_id",
                    "general_account_id"
                }
            );

            var rows = new List<ExpenseActualPreviewRow>();

            // Fail loud instead of silently returning empty — a malformed response here used to
            // read identically to "Odoo genuinely has zero activity this period," which let
            // ImportExpenseActualAsync zero out every unmapped TrnExpenses row. A thrown exception
            // propagates to the controller's existing try/catch (success:false), aborting before
            // any write happens, instead of masquerading as a legitimate empty sync.
            if (result.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException(
                    "Odoo returned an unexpected response for account.analytic.line — aborting sync rather than treating it as zero activity.");
            }

            var sourceDepts = result.EnumerateArray()
                .Select(item => ReadMany2One(item, "x_plan2_id"))
                .Where(x => x.Id > 0 && !string.IsNullOrWhiteSpace(x.Name))
                .GroupBy(x => x.Id)
                .Select(g => g.First())
                .ToList();

            var deptShortNameById = new Dictionary<int, string>();

            if (sourceDepts.Count > 0)
            {
                var deptJson = await odoo.SearchReadAsync(
                    "hr.department",
                    Array.Empty<object?>(),
                    new[] { "id", "name", "complete_name", "x_studio_short_name" }
                );

                // Required source, same reasoning as the account.analytic.line check above — if
                // this comes back malformed, every analytic-line-based row would silently fail to
                // resolve a dept short name (IsMapped=false) while the fixed MoveLineOnlyAccountConfig
                // rows (Depreciation/GA/Planning/Import Charge) still look fine, since they don't
                // depend on this lookup — a partial failure that previewRows/mappedRows counts alone
                // wouldn't catch. Fail loud instead.
                if (deptJson.ValueKind != JsonValueKind.Array)
                {
                    throw new InvalidOperationException(
                        "Odoo returned an unexpected response for hr.department — aborting sync rather than resolving every department as unmapped.");
                }

                var hrDeptRows = new List<(string Name, string CompleteName, string? ShortName)>();

                foreach (var d in deptJson.EnumerateArray())
                {
                    hrDeptRows.Add((
                        OdooRpcClient.Str(d, "name") ?? string.Empty,
                        OdooRpcClient.Str(d, "complete_name") ?? string.Empty,
                        OdooRpcClient.Str(d, "x_studio_short_name")
                    ));
                }

                foreach (var sourceDept in sourceDepts)
                {
                    var normalizedSourceName = NormalizeDeptName(sourceDept.Name);

                    var matchedDept = hrDeptRows.FirstOrDefault(x =>
                        NormalizeDeptName(x.Name) == normalizedSourceName ||
                        NormalizeDeptName(x.CompleteName) == normalizedSourceName
                    );

                    var shortName = NormalizeMapPart(matchedDept.ShortName);

                    if (string.IsNullOrWhiteSpace(shortName))
                    {
                        shortName = NormalizeMapPart(ExtractDeptShortNameFromOdooDeptName(sourceDept.Name));
                    }

                    if (!string.IsNullOrWhiteSpace(shortName))
                    {
                        deptShortNameById[sourceDept.Id] = shortName;
                    }
                }
            }

            foreach (var item in result.EnumerateArray())
            {
                var dept = ReadMany2One(item, "x_plan2_id");
                var account = ReadMany2One(item, "general_account_id");

                var sourceAmount = ReadDecimal(item, "amount");
                var actualAmount = Math.Max(0m, sourceAmount * -1);

                var accountCode = ExtractAccountCode(account.Name);
                var accountName = ExtractAccountName(account.Name);
                var deptShortName = deptShortNameById.TryGetValue(dept.Id, out var shortName)
                    ? shortName
                    : null;

                int? mapGlDeptId = null;
                var isMapped = false;
                var mapMessage = string.Empty;

                if (AccountsForcedToEn.Contains(accountCode))
                {
                    var mapKey = BuildMapKey(accountCode, "EN");

                    if (mapDict.TryGetValue(mapKey, out var foundMapGlDeptId))
                    {
                        mapGlDeptId = foundMapGlDeptId;
                        isMapped = true;
                        mapMessage = "Matched MasMapGlDept (forced to EN regardless of source dept)";
                    }
                    else
                    {
                        mapMessage = $"MasMapGlDept not found for key: {mapKey}";
                    }
                }
                else if (dept.Id <= 0)
                {
                    mapMessage = "Odoo row has no department";
                }
                else if (string.IsNullOrWhiteSpace(deptShortName))
                {
                    mapMessage = $"Department short name not found for Odoo dept: {dept.Name}";
                }
                else
                {
                    var targetDeptShortName = ResolveActualTargetDept(accountCode, deptShortName);

                    var mapKey = BuildMapKey(accountCode, targetDeptShortName);

                    if (mapDict.TryGetValue(mapKey, out var foundMapGlDeptId))
                    {
                        mapGlDeptId = foundMapGlDeptId;
                        isMapped = true;
                        mapMessage = "Matched MasMapGlDept";
                    }
                    else
                    {
                        mapMessage = $"MasMapGlDept not found for key: {mapKey}";
                    }
                }

                rows.Add(new ExpenseActualPreviewRow
                {
                    AccountCode = accountCode,
                    AccountName = accountName,
                    SourceAccountId = account.Id,
                    SourceDeptId = dept.Id,
                    SourceDeptName = dept.Name,
                    DeptShortName = deptShortName,
                    MapGlDeptId = mapGlDeptId,
                    SourceAmount = sourceAmount,
                    ActualAmount = actualAmount,
                    IsMapped = isMapped,
                    MapMessage = mapMessage
                });
            }

            if (moveLineOnlyAccounts.Count > 0)
            {
                var balanceByAccountId = new Dictionary<int, decimal>();

                async Task FetchMoveLineBalancesAsync(string[] codes, bool requirePartner)
                {
                    if (codes.Length == 0)
                    {
                        return;
                    }

                    var domain = new List<object?>
                    {
                        new object[] { "account_id.code", "in", codes },
                        new object[] { "date", ">=", dateFromText },
                        new object[] { "date", "<=", dateToText },
                        new object[] { "parent_state", "=", "posted" }
                    };
                    if (requirePartner)
                    {
                        domain.Add(new object[] { "partner_id", "!=", false });
                    }

                    var moveLineResult = await odoo.ReadGroupAsync(
                        "account.move.line",
                        domain.ToArray(),
                        new[] { "balance:sum" },
                        new[] { "account_id" }
                    );

                    // Required source — these accounts (Depreciation/GA/Planning/Import Charge)
                    // always get a row added below regardless of whether this call actually found
                    // anything, so a malformed response used to silently fall back to balance=0 via
                    // TryGetValue, indistinguishable from a genuine zero-activity period. Fail loud
                    // instead of letting that degrade quietly.
                    if (moveLineResult.ValueKind != JsonValueKind.Array)
                    {
                        throw new InvalidOperationException(
                            "Odoo returned an unexpected response for account.move.line — aborting sync rather than treating it as zero balance.");
                    }

                    foreach (var group in moveLineResult.EnumerateArray())
                    {
                        var account = ReadMany2One(group, "account_id");
                        if (account.Id > 0)
                        {
                            balanceByAccountId[account.Id] = ReadDecimal(group, "balance");
                        }
                    }
                }

                var partnerRequiredCodes = moveLineOnlyAccounts.Keys
                    .Where(c => MoveLineOnlyAccountConfig[c].RequirePartner)
                    .ToArray();
                var partnerNotRequiredCodes = moveLineOnlyAccounts.Keys
                    .Where(c => !MoveLineOnlyAccountConfig[c].RequirePartner)
                    .ToArray();

                await FetchMoveLineBalancesAsync(partnerRequiredCodes, requirePartner: true);
                await FetchMoveLineBalancesAsync(partnerNotRequiredCodes, requirePartner: false);

                foreach (var (accountCode, info) in moveLineOnlyAccounts)
                {
                    var deptShortName = MoveLineOnlyAccountConfig[accountCode].DeptShortName;
                    var balance = balanceByAccountId.TryGetValue(info.Id, out var b) ? b : 0m;
                    var mapKey = BuildMapKey(accountCode, deptShortName);
                    var isMapped = mapDict.TryGetValue(mapKey, out var mapGlDeptId);

                    rows.Add(new ExpenseActualPreviewRow
                    {
                        AccountCode = accountCode,
                        AccountName = info.Name,
                        SourceAccountId = info.Id,
                        SourceDeptId = 0,
                        SourceDeptName = $"{deptShortName} (account.move.line — no cost center)",
                        DeptShortName = deptShortName,
                        MapGlDeptId = isMapped ? mapGlDeptId : null,
                        SourceAmount = balance,
                        ActualAmount = Math.Max(0m, balance),
                        IsMapped = isMapped,
                        MapMessage = isMapped
                            ? $"Matched MasMapGlDept (account.move.line, GL fixed to {deptShortName})"
                            : $"MasMapGlDept not found for key: {mapKey}"
                    });
                }
            }

            return rows
                .OrderBy(x => x.AccountCode)
                .ThenBy(x => x.SourceDeptName)
                .ToList();
        }

        private static (int Id, string Name) ReadMany2One(JsonElement item, string propertyName)
        {
            if (!item.TryGetProperty(propertyName, out var prop))
            {
                return (0, string.Empty);
            }

            if (prop.ValueKind != JsonValueKind.Array || prop.GetArrayLength() < 2)
            {
                return (0, string.Empty);
            }

            var id = prop[0].ValueKind == JsonValueKind.Number
                ? prop[0].GetInt32()
                : 0;

            var name = prop[1].ValueKind == JsonValueKind.String
                ? prop[1].GetString() ?? string.Empty
                : string.Empty;

            return (id, name);
        }

        private static decimal ReadDecimal(JsonElement item, string propertyName)
        {
            if (!item.TryGetProperty(propertyName, out var prop))
            {
                return 0;
            }

            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out var value))
            {
                return value;
            }

            return 0;
        }

        private static string ExtractAccountCode(string accountText)
        {
            if (string.IsNullOrWhiteSpace(accountText))
            {
                return string.Empty;
            }

            var parts = accountText.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);

            return parts.Length > 0 ? parts[0] : accountText;
        }

        private static string ExtractAccountName(string accountText)
        {
            if (string.IsNullOrWhiteSpace(accountText))
            {
                return string.Empty;
            }

            var parts = accountText.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);

            return parts.Length > 1 ? parts[1] : accountText;
        }

        private static string BuildMapKey(string accountCode, string deptShortName)
        {
            return $"{NormalizeMapPart(accountCode)}|{NormalizeMapPart(deptShortName)}";
        }

        private static string NormalizeMapPart(string? value)
        {
            return (value ?? string.Empty).Trim().ToUpperInvariant();
        }

        private static string? ExtractDeptShortNameFromDeptCode(string? deptCode)
        {
            if (string.IsNullOrWhiteSpace(deptCode))
            {
                return null;
            }

            var value = deptCode.Trim().ToUpperInvariant();

            // ตัวอย่าง 02AF → AF
            if (value.Length >= 4)
            {
                return value.Substring(2, 2);
            }

            // เผื่อในอนาคตมีค่าเป็น AF ตรง ๆ
            if (value.Length == 2)
            {
                return value;
            }

            return null;
        }
        private static int ReadInt(JsonElement item, string propertyName)
        {
            if (!item.TryGetProperty(propertyName, out var prop))
            {
                return 0;
            }

            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var value))
            {
                return value;
            }

            return 0;
        }

        private static string NormalizeDeptName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return string.Empty;
            }

            var value = name.Trim().ToLowerInvariant();

            value = System.Text.RegularExpressions.Regex.Replace(value, @"^\d+\s*-\s*", "");
            value = value.Replace("&", "and");
            value = System.Text.RegularExpressions.Regex.Replace(value, @"\s+", "");

            return value;
        }
        private static string? ExtractDeptShortNameFromOdooDeptName(string? deptName)
        {
            if (string.IsNullOrWhiteSpace(deptName))
            {
                return null;
            }

            var value = deptName.Trim().ToUpperInvariant();

            value = System.Text.RegularExpressions.Regex.Replace(value, @"^\d+\s*-\s*", "");
            value = value.Replace("&", "AND");
            value = System.Text.RegularExpressions.Regex.Replace(value, @"\s+", " ").Trim();


            return value switch
            {
                "SAFETY ENVIRONMENT" => "SE",
                "SAFETY AND ENVIRONMENT" => "SE",
                "SAFETY HEALTH AND ENVIRONMENT" => "SE",

                "QUALITY ASSURANCE AND QUALITY CONTROL" => "QA",
                "ENGINEERING AND TOOLING" => "EN",
                "TAPPING AND CUTTING" => "TP",
                
                "WAREHOUSE AND DELIVERY" => "WH",
                "DELIVERY AND WAREHOUSE" => "WH",
                _ => null
            };
        }

        private static readonly string[] AccountsRedirectedToHr =
        {
            "51100", "51200", "51300",
            "51101", "51201",
            "51102", "51202", "51301", "51302"
        };

        private static string? ResolveActualTargetDept(
            string accountCode,
            string? sourceDeptShortName)
        {
            if (AccountsRedirectedToHr.Contains(accountCode) &&
                sourceDeptShortName is "FM" or "TP" or "FI")
            {
                return "HR";
            }

            return sourceDeptShortName;
        }
    }
}
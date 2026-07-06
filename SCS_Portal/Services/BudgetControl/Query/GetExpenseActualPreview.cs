using System.Text.Json;
using Microsoft.EntityFrameworkCore;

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
        public async Task<List<ExpenseActualPreviewRow>> PreviewExpenseActualAsync(int year, int month)
        {
            var dateFrom = new DateTime(year, month, 1);
            var dateTo = dateFrom.AddMonths(1).AddDays(-1);

            var dateFromText = dateFrom.ToString("yyyy-MM-dd");
            var dateToText = dateTo.ToString("yyyy-MM-dd");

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

            if (accountRecords.ValueKind == JsonValueKind.Array)
            {
                foreach (var record in accountRecords.EnumerateArray())
                {
                    var accountId = ReadInt(record, "id");

                    if (accountId > 0)
                    {
                        accountIds.Add(accountId);
                    }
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
                .ToDictionary( g => g.Key,g => g.First().map_gl_dept_id);

            var activeDeptShortNames = mapRows
                .Select(x => ExtractDeptShortNameFromDeptCode(x.dept_cmb2code))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => NormalizeMapPart(x))
                .Distinct()
                .ToHashSet();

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

            if (result.ValueKind != JsonValueKind.Array)
            {
                return rows;
            }

            foreach (var item in result.EnumerateArray())
            {
                var dept = ReadMany2One(item, "x_plan2_id");
                var account = ReadMany2One(item, "general_account_id");

                var sourceAmount = ReadDecimal(item, "amount");
                var actualAmount = sourceAmount * -1;

                var accountCode = ExtractAccountCode(account.Name);
                var accountName = ExtractAccountName(account.Name);
                var deptShortName = ResolveDeptShortName(dept.Name);

                int? mapGlDeptId = null;
                var isMapped = false;
                var mapMessage = string.Empty;

                if (string.IsNullOrWhiteSpace(deptShortName))
                {
                    mapMessage = "Department not mapped or skipped";
                }
                else
                {
                    var mapKey = BuildMapKey(accountCode, deptShortName);

                    if (mapDict.TryGetValue(mapKey, out var foundMapGlDeptId))
                    {
                        mapGlDeptId = foundMapGlDeptId;
                        isMapped = true;
                        mapMessage = "Matched MasMapGlDept";
                    }
                    else
                    {
                        mapMessage = "MasMapGlDept not found";
                    }
                }

                rows.Add(new ExpenseActualPreviewRow
                {
                    AccountCode = accountCode, AccountName = accountName, SourceAccountId = account.Id, 
                    SourceDeptId = dept.Id, SourceDeptName = dept.Name, DeptShortName = deptShortName, 
                    MapGlDeptId = mapGlDeptId, SourceAmount = sourceAmount, ActualAmount = actualAmount, IsMapped = isMapped,MapMessage = mapMessage
                });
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

        private static string? ResolveDeptShortName(string sourceDeptName)
        {
            var normalized = NormalizeDeptName(sourceDeptName);

            if (normalized.Contains("accountingandfinance"))
            {
                return "AF";
            }

            if (normalized.Contains("generalaffairs"))
            {
                return "GA";
            }

            if (normalized.Contains("humanresources"))
            {
                return "HR";
            }

            if (normalized.Contains("salesandmarketing"))
            {
                return "MK";
            }

            // QA/QC พักไว้ก่อน เพราะ Odoo รวม QA/QC แต่ระบบ HR/DB อาจแยก QA กับ QC
            if (normalized.Contains("qualityassuranceandqualitycontrol"))
            {
                return null;
            }

            return null;
        }

        private static string NormalizeDeptName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return string.Empty;
            }

            var value = name.Trim().ToLower();

            value = System.Text.RegularExpressions.Regex.Replace(value, @"^\d+\s*-\s*", "");
            value = value.Replace("&", "and");
            value = System.Text.RegularExpressions.Regex.Replace(value, @"\s+", "");

            return value;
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
    }
}
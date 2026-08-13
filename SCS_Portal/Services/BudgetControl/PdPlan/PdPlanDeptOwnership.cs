using SCS_Portal.Helpers;

namespace SCS_Portal.Services.BudgetControl.PdPlan
{
    internal static class PdPlanDeptOwnership
    {
        public static string? NormalizeCode(string? code)
        {
            var normalized = DeptCodeHelper.Strip(code);
            return normalized.Length == 0 ? null : normalized;
        }

        public static List<string> NormalizeCodes(IEnumerable<string>? codes)
        {
            return (codes ?? Enumerable.Empty<string>())
                .Select(NormalizeCode)
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code => code!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(code => code)
                .ToList();
        }
    }
}

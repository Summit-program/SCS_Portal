using System.Text.RegularExpressions;

namespace SCS_Portal.Helpers
{
    public static class EmailValidator
    {
        // Must have local-part, an '@', a domain, and a TLD (a dot followed by 2+ letters), e.g. user@scseira.com
        private static readonly Regex EmailRegex = new(
            @"^[^@\s]+@[^@\s]+\.[A-Za-z]{2,}$",
            RegexOptions.Compiled);

        public static bool IsValidEmail(string? email)
            => !string.IsNullOrWhiteSpace(email) && EmailRegex.IsMatch(email.Trim());
    }
}

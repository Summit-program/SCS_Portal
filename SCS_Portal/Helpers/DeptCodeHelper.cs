namespace SCS_Portal.Helpers
{
    public static class DeptCodeHelper
    {
        // Tiger PNM_Cmb2.Cmb2Code carries a numeric prefix/suffix (e.g. "06IT", "11TL01").
        // Strip the digits and keep the letters, upper-cased, to get the display code: "06IT" -> "IT".
        public static string Strip(string? code)
            => new string((code ?? "").Where(char.IsLetter).ToArray()).ToUpperInvariant();
    }
}

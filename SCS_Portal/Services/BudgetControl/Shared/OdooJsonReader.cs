using System.Text.Json;

namespace SCS_Portal.Services.BudgetControl.Shared
{
    /// <summary>
    /// Reading values out of an Odoo RPC response, which returns <c>false</c> for an unset field
    /// of any type rather than null or a zero.
    /// </summary>
    /// <remarks>
    /// Shared by the Expenses actual preview and the PD Plan actual sync — both walk the same
    /// account.move.line shapes, and a difference in how they read a missing amount would show
    /// up as two screens disagreeing about the same figure.
    /// </remarks>
    internal static class OdooJsonReader
    {
        /// <summary>The numeric property, or 0 when it is absent or not a number.</summary>
        public static decimal ReadDecimal(JsonElement item, string propertyName)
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
    }
}

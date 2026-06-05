namespace SCS_Portal.Services.Odoo.DailyDeliveryReport
{
    public interface IDailyDeliveryReportService
    {
        // Returns sale.order.lines due up to (and including) maxDate — that day plus older,
        // older/undated lines kept only when still short. Defaults to today when maxDate is null.
        // The status/customer/custPart/scsPart filters are applied server-side to the built rows.
        Task<DailyDeliveryReportResult> GetReportAsync(
            string? maxDate = null, string? status = null, string? customer = null,
            string? custPart = null, string? scsPart = null, string? scsCode = null,
            int? scanMonths = null);

        // Renders the given rows (the client's currently-filtered set) to an .xlsx workbook.
        (byte[] bytes, string fileName) BuildExcel(IReadOnlyList<DailyDeliveryRow> rows);
    }
}

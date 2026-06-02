namespace SCS_Portal.Services.Odoo.DailyDeliveryReport
{
    public interface IDailyDeliveryReportService
    {
        // Returns every sale.order.line of the sale.orders whose header commitment_date is today.
        Task<DailyDeliveryReportResult> GetReportAsync();

        // Renders the given rows (the client's currently-filtered set) to an .xlsx workbook.
        (byte[] bytes, string fileName) BuildExcel(IReadOnlyList<DailyDeliveryRow> rows);
    }
}

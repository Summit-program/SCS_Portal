using ClosedXML.Excel;

namespace SCS_Portal.Services.Odoo.DailyDeliveryReport
{
    public partial class DailyDeliveryReportService
    {
        private static readonly string[] ExcelHeaders =
        {
            "Status", "Sale Order", "Delivery Date", "Customer Code", "Customer Name",
            "Short Name", "Ship To", "Customer Part Name", "Ref. Customer's PO",
            "SCS Code", "SCS Part", "Description", "Qty", "Left", "Delivery Quantity",
            "Invoiced Quantity", "Back Order", "FM", "TP", "CT", "FI", "OS", "FG",
            "Diff", "Total FG"
        };

        // Builds the xlsx from the rows the client currently shows (after on-screen filtering),
        // so the export always matches the UI.
        public (byte[] bytes, string fileName) BuildExcel(IReadOnlyList<DailyDeliveryRow> rows)
        {
            rows ??= new List<DailyDeliveryRow>();

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Daily Delivery");

            // Header row — like the on-screen table header (bold, light grey, centered)
            for (int c = 0; c < ExcelHeaders.Length; c++)
                ws.Cell(1, c + 1).Value = ExcelHeaders[c];

            var head = ws.Range(1, 1, 1, ExcelHeaders.Length);
            head.Style.Font.Bold = true;
            head.Style.Fill.BackgroundColor = XLColor.FromHtml("#F8F9FA");
            head.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            var row = 2;
            foreach (var r in rows)
            {
                // Status — icon only, like the UI: ⚑ delivered & invoiced, ⚠ invoice pending,
                // 🔥 back order, blank otherwise.
                var status = ws.Cell(row, 1);
                var (statusGlyph, statusColor) = r.Status switch
                {
                    "done" => ("⚑", "#198754"),
                    "invoice" => ("⚠", "#FFC107"),
                    "backorder" => ("🔥", "#DC3545"),
                    _ => ("", "#000000")
                };
                status.Value = statusGlyph;
                status.Style.Font.FontColor = XLColor.FromHtml(statusColor);
                status.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                ws.Cell(row, 2).Value = r.SoName;
                ws.Cell(row, 3).Value = r.DeliveryDate;
                ws.Cell(row, 4).Value = r.CustomerCode;
                ws.Cell(row, 5).Value = r.CustomerName;
                ws.Cell(row, 6).Value = r.ShortName;
                ws.Cell(row, 7).Value = r.ShipTo;
                ws.Cell(row, 8).Value = r.CustomerPartName;
                ws.Cell(row, 9).Value = r.CustomerPo;
                ws.Cell(row, 10).Value = r.ScsCode;
                ws.Cell(row, 11).Value = r.ScsPart;
                ws.Cell(row, 12).Value = r.Description;
                ws.Cell(row, 13).Value = r.Qty;
                ws.Cell(row, 14).Value = r.Left;
                ws.Cell(row, 15).Value = r.DeliveryQty;
                ws.Cell(row, 16).Value = r.InvoicedQty;
                ws.Cell(row, 17).Value = r.BackOrder;
                ws.Cell(row, 18).Value = r.Fm;
                ws.Cell(row, 19).Value = r.Tp;
                ws.Cell(row, 20).Value = r.Ct;
                ws.Cell(row, 21).Value = r.Fi;
                ws.Cell(row, 22).Value = r.Os;
                ws.Cell(row, 23).Value = r.Fg;
                ws.Cell(row, 24).Value = r.Diff;
                ws.Cell(row, 25).Value = r.TotalFg;

                // Numeric columns right-aligned, like the UI (qty columns + warehouse on-hand)
                ws.Range(row, 13, row, 25).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

                // Negative Left / running FG / Diff in red, like the UI.
                if (r.Left < 0) ws.Cell(row, 14).Style.Font.FontColor = XLColor.FromHtml("#DC3545");
                if (r.Fg < 0) ws.Cell(row, 23).Style.Font.FontColor = XLColor.FromHtml("#DC3545");
                if (r.Diff < 0) ws.Cell(row, 24).Style.Font.FontColor = XLColor.FromHtml("#DC3545");

                // Row highlight, matching the on-screen colors: red (critical) over yellow (partial).
                if (r.CriticalShortage)
                    ws.Range(row, 1, row, ExcelHeaders.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#F2DCDB");
                else if (r.StockShortage)
                    ws.Range(row, 1, row, ExcelHeaders.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF3CD");

                row++;
            }

            // Table look: borders around the whole grid + frozen header + auto-fit columns
            var used = ws.Range(1, 1, Math.Max(1, row - 1), ExcelHeaders.Length);
            used.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            used.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            ws.SheetView.FreezeRows(1);
            ws.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            var today = DateTime.UtcNow.AddHours(7).ToString("yyyy-MM-dd");
            return (stream.ToArray(), $"DailyDeliveryReport_{today}.xlsx");
        }
    }
}

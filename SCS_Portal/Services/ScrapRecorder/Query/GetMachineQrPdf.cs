using iTextSharp.text;
using iTextSharp.text.pdf;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Services.ScrapRecorder
{
    public partial class ScrapRecorderService
    {
        // One-click QR sheet: a PDF of machines (data read fresh at click time), 4 big QR
        // stickers per A4 page (2×2) with a "DEPT : MACHINE" label under each. QR content is
        // "DEPT:MACHINE" (e.g. FM:FM010) — the format the PM Check Sheet entry page's scanner
        // parses. dept/machine mirror the Manage Machine & Dept page filters (dept = exact,
        // machine = contains) so the download matches what's on screen.
        public async Task<(byte[] bytes, string fileName)> GetMachineQrPdfAsync(string? dept = null, string? machine = null)
        {
            var query = _s1context.MasMapWorkCenter.AsNoTracking().AsQueryable();
            if (Enum.TryParse<scrap_dept>(dept, out var deptEnum))
                query = query.Where(m => m.map_work_center_dept == deptEnum);
            if (!string.IsNullOrWhiteSpace(machine))
                query = query.Where(m => m.map_work_center_machine.ToLower().Contains(machine.ToLower()));

            var machines = await query
                .OrderBy(m => m.map_work_center_dept)
                .ThenBy(m => m.map_work_center_machine)
                .ToListAsync();

            using var ms = new MemoryStream();
            var doc = new Document(PageSize.A4, 36f, 36f, 36f, 36f);
            PdfWriter.GetInstance(doc, ms);
            doc.Open();

            var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 16f);
            var labelFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 18f);

            var title = new Paragraph($"Machine QR Codes  ({DateTime.Now:dd/MM/yyyy})", titleFont)
            {
                Alignment = Element.ALIGN_CENTER,
                SpacingAfter = 10f
            };
            doc.Add(title);

            using var qrGenerator = new QRCodeGenerator();

            // 2 columns × 2 fixed-height rows per page = 4 large stickers per A4.
            var table = new PdfPTable(2) { WidthPercentage = 100f };

            foreach (var m in machines)
            {
                using var qrData = qrGenerator.CreateQrCode($"{m.map_work_center_dept}:{m.map_work_center_machine}", QRCodeGenerator.ECCLevel.H);
                using var qrPng = new PngByteQRCode(qrData);
                var img = Image.GetInstance(qrPng.GetGraphic(10));
                img.ScaleAbsolute(230f, 230f);
                img.Alignment = Element.ALIGN_CENTER;

                var cell = new PdfPCell
                {
                    FixedHeight = 355f,
                    Padding = 10f,
                    PaddingTop = 40f,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    BorderColor = new BaseColor(210, 210, 210)
                };
                cell.AddElement(img);
                cell.AddElement(new Paragraph($"{m.map_work_center_dept} : {m.map_work_center_machine}", labelFont)
                {
                    Alignment = Element.ALIGN_CENTER,
                    SpacingBefore = 10f
                });
                table.AddCell(cell);
            }

            table.CompleteRow(); // pad the last row so borders stay even
            doc.Add(table);

            doc.Close();
            return (ms.ToArray(), $"Machine_QR_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
        }
    }
}

using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace SCS_Portal.Services.PMCheckSheet
{
    public partial class PMCheckSheetService
    {
        public async Task<(byte[] bytes, string fileName)> ExportExcelAsync(CheckSheetDatatableParams p)
        {
            var query = _s1context.TrnCheckSheet.AsNoTracking().AsQueryable();

            if (!string.IsNullOrEmpty(p.FromDate) && DateTime.TryParse(p.FromDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var from))
                query = query.Where(t => t.check_sheet_datetime >= from);

            if (!string.IsNullOrEmpty(p.ToDate) && DateTime.TryParse(p.ToDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var to))
                query = query.Where(t => t.check_sheet_datetime < to.AddDays(1));

            if (p.WorkCenterId.HasValue)
                query = query.Where(t => t.map_work_center_id == p.WorkCenterId.Value);

            if (!string.IsNullOrEmpty(p.Dept))
                query = query.Where(t => _s1context.MasMapWorkCenter
                    .Any(m => m.map_work_center_id == t.map_work_center_id && m.map_work_center_dept.ToString() == p.Dept));

            var allRows = await query
                .OrderByDescending(t => t.check_sheet_datetime)
                .Select(t => new ExportRow
                {
                    Id = t.check_sheet_id,
                    Date = t.check_sheet_datetime,
                    InspectorId = t.check_sheet_inspector_id,
                    Status = t.check_sheet_status,
                    ApprovedBy = t.check_sheet_approved_by,
                    Remark = t.check_sheet_remark,
                    Machine = _s1context.MasMapWorkCenter
                        .Where(m => m.map_work_center_id == t.map_work_center_id)
                        .Select(m => m.map_work_center_machine).FirstOrDefault(),
                    Dept = _s1context.MasMapWorkCenter
                        .Where(m => m.map_work_center_id == t.map_work_center_id)
                        .Select(m => m.map_work_center_dept.ToString()).FirstOrDefault(),
                    NgCount = _s1context.TrnCheckSheetDetail
                        .Count(d => d.check_sheet_id == t.check_sheet_id && d.check_sheet_detail_result != "P")
                })
                .ToListAsync();

            var personCodes = allRows
                .SelectMany(r => new[] { r.InspectorId, r.ApprovedBy })
                .Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();

            var nameMap = await _tigercontext.PNT_Person
                .Where(person => person.PersonCode != null && personCodes.Contains(person.PersonCode))
                .Select(person => new { PersonCode = person.PersonCode!, Name = (person.FnameE + " " + person.LnameE).Trim() })
                .ToDictionaryAsync(person => person.PersonCode, person => person.Name);

            string ResolveName(string? code) =>
                !string.IsNullOrEmpty(code) && nameMap.TryGetValue(code, out var n) ? n : (code ?? "");

            var headers = new[] { "#", "Date/Time", "Dept", "Machine", "Inspector", "Abnormal", "Status", "Approved By", "Remark" };

            using var wb = new XLWorkbook();

            foreach (var (sheetName, rows) in new (string, IEnumerable<ExportRow>)[]
            {
                ("Pending", allRows.Where(r => r.Status == "pending")),
                ("Checked", allRows.Where(r => r.Status == "approved" || r.Status == "rejected"))
            })
            {
                var ws = wb.Worksheets.Add(sheetName);
                for (int i = 0; i < headers.Length; i++)
                {
                    ws.Cell(1, i + 1).Value = headers[i];
                    ws.Cell(1, i + 1).Style.Font.Bold = true;
                    ws.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#4472C4");
                    ws.Cell(1, i + 1).Style.Font.FontColor = XLColor.White;
                }

                int rowIdx = 2;
                foreach (var r in rows)
                {
                    ws.Cell(rowIdx, 1).Value = r.Id;
                    ws.Cell(rowIdx, 2).Value = r.Date.ToString("dd/MM/yyyy HH:mm");
                    ws.Cell(rowIdx, 3).Value = r.Dept ?? "";
                    ws.Cell(rowIdx, 4).Value = r.Machine ?? "";
                    ws.Cell(rowIdx, 5).Value = ResolveName(r.InspectorId);
                    ws.Cell(rowIdx, 6).Value = r.NgCount;
                    ws.Cell(rowIdx, 7).Value = r.Status;
                    ws.Cell(rowIdx, 8).Value = r.ApprovedBy != null ? ResolveName(r.ApprovedBy) : "";
                    ws.Cell(rowIdx, 9).Value = r.Remark ?? "";

                    if (rowIdx % 2 == 1)
                        ws.Row(rowIdx).Style.Fill.BackgroundColor = XLColor.FromHtml("#F2F2F2");

                    rowIdx++;
                }

                ws.Columns().AdjustToContents();
            }

            using var ms = new MemoryStream();
            wb.SaveAs(ms);

            var fileName = $"PMCheckSheet_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
            return (ms.ToArray(), fileName);
        }

        private class ExportRow
        {
            public int Id { get; set; }
            public DateTime Date { get; set; }
            public string? Dept { get; set; }
            public string? Machine { get; set; }
            public string? InspectorId { get; set; }
            public int NgCount { get; set; }
            public string? Status { get; set; }
            public string? ApprovedBy { get; set; }
            public string? Remark { get; set; }
        }
    }
}

using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace SCS_Portal.Services.DummyTracking
{
    public partial class DummyTrackingService
    {
        public async Task<(byte[] bytes, string fileName)> ExportExcelAsync(DummyTrackingDatatableParams p)
        {
            var baseQuery = _s1context.TrnDummyTracking.AsNoTracking().AsQueryable();

            if (!string.IsNullOrEmpty(p.FromDate) && DateTime.TryParse(p.FromDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var from))
                baseQuery = baseQuery.Where(t => t.dummy_tracking_date >= from);

            if (!string.IsNullOrEmpty(p.ToDate) && DateTime.TryParse(p.ToDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var to))
                baseQuery = baseQuery.Where(t => t.dummy_tracking_date < to.AddDays(1));

            if (p.WorkCenterId.HasValue)
                baseQuery = baseQuery.Where(t => t.map_work_center_id == p.WorkCenterId.Value);

            var allRows = await baseQuery
                .OrderByDescending(t => t.dummy_tracking_id)
                .Select(t => new ExportRow
                {
                    Id = t.dummy_tracking_id,
                    Date = t.dummy_tracking_date,
                    Part = t.dummy_tracking_part,
                    Lot = t.dummy_tracking_lot,
                    Qty = t.dummy_tracking_qty,
                    AdjusterId = t.dummy_tracking_adjuster_id,
                    OperatorId = t.dummy_tracking_operator_id,
                    Result = t.dummy_tracking_result,
                    Status = t.dummy_tracking_status,
                    ApprovedBy = t.dummy_tracking_approved_by,
                    Remark = t.dummy_tracking_remark,
                    Machine = _s1context.MasMapWorkCenter
                        .Where(m => m.map_work_center_id == t.map_work_center_id)
                        .Select(m => m.map_work_center_machine).FirstOrDefault(),
                    Dept = _s1context.MasMapWorkCenter
                        .Where(m => m.map_work_center_id == t.map_work_center_id)
                        .Select(m => m.map_work_center_dept).FirstOrDefault()
                })
                .ToListAsync();

            var personCodes = allRows
                .SelectMany(r => new[] { r.AdjusterId, r.OperatorId, r.ApprovedBy })
                .Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();

            // Tiger HR can hold duplicate/ghost rows per PersonCode; de-dup preferring the active
            // row so ToDictionary can't throw on a duplicate key.
            var nameMap = (await _tigercontext.PNT_Person
                .Where(person => person.PersonCode != null && personCodes.Contains(person.PersonCode))
                .Select(person => new { PersonCode = person.PersonCode!, Name = (person.FnameE + " " + person.LnameE).Trim(), person.ResignStatus, person.ChkDeletePerson })
                .ToListAsync())
                .GroupBy(person => person.PersonCode)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.ChkDeletePerson)
                          .ThenByDescending(x => x.ResignStatus)
                          .First().Name);

            string ResolveName(string? code) =>
                !string.IsNullOrEmpty(code) && nameMap.TryGetValue(code, out var n) ? n : (code ?? "");

            var headers = new[] { "#", "Date/Time", "Machine", "Dept", "Part", "Lot", "Qty", "Adjuster", "Operator", "Result", "Status", "Approved By", "Remark" };

            using var wb = new XLWorkbook();

            foreach (var (sheetName, rows) in new (string, IEnumerable<ExportRow>)[]
            {
                ("Pending",  allRows.Where(r => r.Status == "pending")),
                ("Approved", allRows.Where(r => r.Status == "approved" || r.Status == "rejected"))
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
                    ws.Cell(rowIdx, 3).Value = r.Machine ?? "";
                    ws.Cell(rowIdx, 4).Value = r.Dept?.ToString() ?? "";
                    ws.Cell(rowIdx, 5).Value = r.Part ?? "";
                    ws.Cell(rowIdx, 6).Value = r.Lot ?? "";
                    if (r.Qty.HasValue) ws.Cell(rowIdx, 7).Value = r.Qty.Value;
                    else ws.Cell(rowIdx, 7).Value = "";
                    ws.Cell(rowIdx, 8).Value = ResolveName(r.AdjusterId);
                    ws.Cell(rowIdx, 9).Value = ResolveName(r.OperatorId);
                    ws.Cell(rowIdx, 10).Value = r.Status == "pending" ? "-" : (r.Result ? "Pass" : "Fail");
                    ws.Cell(rowIdx, 11).Value = r.Status;
                    ws.Cell(rowIdx, 12).Value = r.ApprovedBy != null ? ResolveName(r.ApprovedBy) : "";
                    ws.Cell(rowIdx, 13).Value = r.Remark ?? "";

                    if (rowIdx % 2 == 1)
                        ws.Row(rowIdx).Style.Fill.BackgroundColor = XLColor.FromHtml("#F2F2F2");

                    rowIdx++;
                }


                ws.Columns().AdjustToContents();
            }

            using var ms = new MemoryStream();
            wb.SaveAs(ms);

            var fileName = $"DummyTracking_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
            return (ms.ToArray(), fileName);
        }

        private class ExportRow
        {
            public int Id { get; set; }
            public DateTime Date { get; set; }
            public string? Machine { get; set; }
            public object? Dept { get; set; }
            public string? Part { get; set; }
            public string? Lot { get; set; }
            public int? Qty { get; set; }
            public string? AdjusterId { get; set; }
            public string? OperatorId { get; set; }
            public bool Result { get; set; }
            public string? Status { get; set; }
            public string? ApprovedBy { get; set; }
            public string? Remark { get; set; }
        }
    }
}

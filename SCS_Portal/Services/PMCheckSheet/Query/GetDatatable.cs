using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace SCS_Portal.Services.PMCheckSheet
{
    public class CheckSheetDatatableParams
    {
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortCol { get; set; }
        public string? SortDir { get; set; }
        public string? FromDate { get; set; }
        public string? ToDate { get; set; }
        public string? Dept { get; set; }
        public int? WorkCenterId { get; set; }
        public string? Tab { get; set; } // "pending" or "approved"
    }

    public class CheckSheetDatatableRow
    {
        public int check_sheet_id { get; set; }
        public string check_sheet_datetime { get; set; } = string.Empty;
        public string machine { get; set; } = string.Empty;
        public string dept { get; set; } = string.Empty;
        public string inspector_name { get; set; } = string.Empty;
        public string status { get; set; } = string.Empty;
        public string? approved_by_name { get; set; }
        public int ng_count { get; set; }
    }

    public class CheckSheetDatatableResponse
    {
        public bool success { get; set; } = true;
        public string? message { get; set; }
        public List<CheckSheetDatatableRow> data { get; set; } = new();
        public int totalCount { get; set; }
        public int totalPages { get; set; }
        public int page { get; set; }
        public int pageSize { get; set; }
    }

    public partial class PMCheckSheetService
    {
        public async Task<CheckSheetDatatableResponse> GetDatatableAsync(CheckSheetDatatableParams p)
        {
            try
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

                if (p.Tab == "pending")
                    query = query.Where(t => t.check_sheet_status == "pending");
                else if (p.Tab == "approved")
                    // "Checked" tab — anything already processed, approved or rejected (like DummyTracking)
                    query = query.Where(t => t.check_sheet_status == "approved" || t.check_sheet_status == "rejected");

                var total = await query.CountAsync();

                var allowedSortCols = new HashSet<string> { "check_sheet_id", "check_sheet_datetime", "check_sheet_status" };
                var sortCol = !string.IsNullOrEmpty(p.SortCol) && allowedSortCols.Contains(p.SortCol) ? p.SortCol : "check_sheet_datetime";
                query = (p.SortDir ?? "desc").ToLower() == "asc"
                    ? query.OrderBy(t => EF.Property<object>(t, sortCol))
                    : query.OrderByDescending(t => EF.Property<object>(t, sortCol));

                var rows = await query
                    .Skip((p.Page - 1) * p.PageSize)
                    .Take(p.PageSize)
                    .Select(t => new
                    {
                        t.check_sheet_id,
                        t.check_sheet_datetime,
                        t.map_work_center_id,
                        t.check_sheet_inspector_id,
                        t.check_sheet_status,
                        t.check_sheet_approved_by,
                        machine = _s1context.MasMapWorkCenter.Where(m => m.map_work_center_id == t.map_work_center_id).Select(m => m.map_work_center_machine).FirstOrDefault(),
                        dept = _s1context.MasMapWorkCenter.Where(m => m.map_work_center_id == t.map_work_center_id).Select(m => m.map_work_center_dept).FirstOrDefault(),
                        ng_count = _s1context.TrnCheckSheetDetail.Count(d => d.check_sheet_id == t.check_sheet_id && d.check_sheet_detail_result != "P")
                    })
                    .ToListAsync();

                var personCodes = rows
                    .SelectMany(r => new[] { r.check_sheet_inspector_id, r.check_sheet_approved_by })
                    .Where(c => !string.IsNullOrEmpty(c))
                    .Distinct()
                    .ToList();

                var nameMap = await _tigercontext.PNT_Person
                    .Where(pn => pn.PersonCode != null && personCodes.Contains(pn.PersonCode))
                    .Select(pn => new { PersonCode = pn.PersonCode!, Name = (pn.FnameE + " " + pn.LnameE).Trim() })
                    .ToDictionaryAsync(pn => pn.PersonCode, pn => pn.Name);

                string ResolveName(string? code) =>
                    !string.IsNullOrEmpty(code) && nameMap.TryGetValue(code, out var n) ? n : (code ?? "");

                var result = rows.Select(r => new CheckSheetDatatableRow
                {
                    check_sheet_id = r.check_sheet_id,
                    check_sheet_datetime = r.check_sheet_datetime.ToString("dd/MM/yyyy HH:mm"),
                    machine = r.machine ?? "",
                    dept = r.dept.ToString(),
                    inspector_name = ResolveName(r.check_sheet_inspector_id),
                    status = r.check_sheet_status,
                    approved_by_name = r.check_sheet_approved_by != null ? ResolveName(r.check_sheet_approved_by) : null,
                    ng_count = r.ng_count
                }).ToList();

                return new CheckSheetDatatableResponse
                {
                    data = result,
                    totalCount = total,
                    totalPages = (int)Math.Ceiling((double)total / p.PageSize),
                    page = p.Page,
                    pageSize = p.PageSize
                };
            }
            catch (Exception ex)
            {
                return new CheckSheetDatatableResponse { success = false, message = ex.Message };
            }
        }
    }
}

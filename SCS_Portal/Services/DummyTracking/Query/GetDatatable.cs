using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.Enums;
using System.Globalization;

namespace SCS_Portal.Services.DummyTracking
{
    public class DummyTrackingDatatableParams
    {
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortCol { get; set; }
        public string? SortDir { get; set; }
        public string? FromDate { get; set; }
        public string? ToDate { get; set; }
        public int? WorkCenterId { get; set; }
        public string? Status { get; set; }
        public bool? Result { get; set; }
        public string? Tab { get; set; } // "pending" or "approved" — overrides Status
    }

    public class DummyTrackingDatatableRow
    {
        public int dummy_tracking_id { get; set; }
        public string tracking_date { get; set; } = string.Empty;
        public string machine { get; set; } = string.Empty;
        public string dept { get; set; } = string.Empty;
        public string part { get; set; } = string.Empty;
        public string lot { get; set; } = string.Empty;
        public int? qty { get; set; }
        public string adjuster_name { get; set; } = string.Empty;
        public string operator_name { get; set; } = string.Empty;
        public bool result { get; set; }
        public string status { get; set; } = string.Empty;
        public string? approved_by_name { get; set; }
    }

    public class DummyTrackingDatatableResponse
    {
        public bool success { get; set; } = true;
        public string? message { get; set; }
        public List<DummyTrackingDatatableRow> data { get; set; } = new();
        public int totalCount { get; set; }
        public int totalPages { get; set; }
        public int page { get; set; }
        public int pageSize { get; set; }
    }

    public partial class DummyTrackingService
    {
        public async Task<DummyTrackingDatatableResponse> GetDatatableAsync(DummyTrackingDatatableParams p)
        {
            try
            {
            var query = _s1context.TrnDummyTracking.AsNoTracking().AsQueryable();

            if (!string.IsNullOrEmpty(p.FromDate) && DateTime.TryParse(p.FromDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var from))
                query = query.Where(t => t.dummy_tracking_date >= from);

            if (!string.IsNullOrEmpty(p.ToDate) && DateTime.TryParse(p.ToDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var to))
                query = query.Where(t => t.dummy_tracking_date < to.AddDays(1));

            if (p.WorkCenterId.HasValue)
                query = query.Where(t => t.map_work_center_id == p.WorkCenterId.Value);

            if (p.Tab == "pending")
                query = query.Where(t => t.dummy_tracking_status == "pending");
            else if (p.Tab == "approved")
                query = query.Where(t => t.dummy_tracking_status == "approved" || t.dummy_tracking_status == "rejected");
            else if (!string.IsNullOrEmpty(p.Status))
                query = query.Where(t => t.dummy_tracking_status == p.Status);

            if (p.Result.HasValue)
                query = query.Where(t => t.dummy_tracking_result == p.Result.Value);

            var total = await query.CountAsync();

            // p.SortCol is client-supplied; an unknown name crashes EF.Property. Whitelist the real sortable
            // columns and fall back to the default — same safe behavior as the shared DataTableService.
            var allowedSortCols = new HashSet<string>
            {
                "dummy_tracking_id", "dummy_tracking_date", "dummy_tracking_part",
                "dummy_tracking_lot", "dummy_tracking_qty", "dummy_tracking_status", "dummy_tracking_result"
            };
            var sortCol = !string.IsNullOrEmpty(p.SortCol) && allowedSortCols.Contains(p.SortCol)
                ? p.SortCol
                : "dummy_tracking_id";
            query = (p.SortDir ?? "desc").ToLower() == "asc"
                ? query.OrderBy(t => EF.Property<object>(t, sortCol))
                : query.OrderByDescending(t => EF.Property<object>(t, sortCol));

            var rows = await query
                .Skip((p.Page - 1) * p.PageSize)
                .Take(p.PageSize)
                .Select(t => new
                {
                    t.dummy_tracking_id,
                    t.dummy_tracking_date,
                    t.map_work_center_id,
                    t.dummy_tracking_part,
                    t.dummy_tracking_lot,
                    t.dummy_tracking_qty,
                    t.dummy_tracking_adjuster_id,
                    t.dummy_tracking_operator_id,
                    t.dummy_tracking_result,
                    t.dummy_tracking_status,
                    t.dummy_tracking_approved_by,
                    machine = _s1context.MasMapWorkCenter
                        .Where(m => m.map_work_center_id == t.map_work_center_id)
                        .Select(m => m.map_work_center_machine)
                        .FirstOrDefault(),
                    dept = _s1context.MasMapWorkCenter
                        .Where(m => m.map_work_center_id == t.map_work_center_id)
                        .Select(m => m.map_work_center_dept)
                        .FirstOrDefault()
                })
                .ToListAsync();

            var personCodes = rows
                .SelectMany(r => new[] { r.dummy_tracking_adjuster_id, r.dummy_tracking_operator_id, r.dummy_tracking_approved_by })
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct()
                .ToList();

            // Tiger HR can hold duplicate/ghost rows per PersonCode; de-dup preferring the active
            // row so ToDictionary can't throw on a duplicate key.
            var nameMap = (await _tigercontext.PNT_Person
                .Where(p => p.PersonCode != null && personCodes.Contains(p.PersonCode))
                .Select(p => new { PersonCode = p.PersonCode!, Name = (p.FnameE + " " + p.LnameE).Trim(), p.ResignStatus, p.ChkDeletePerson })
                .ToListAsync())
                .GroupBy(p => p.PersonCode)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.ChkDeletePerson)
                          .ThenByDescending(x => x.ResignStatus)
                          .First().Name);

            string ResolveName(string? code) =>
                !string.IsNullOrEmpty(code) && nameMap.TryGetValue(code, out var n) ? n : (code ?? "");

            var result = rows.Select(r => new DummyTrackingDatatableRow
            {
                dummy_tracking_id = r.dummy_tracking_id,
                tracking_date = r.dummy_tracking_date.ToString("dd/MM/yyyy HH:mm"),
                machine = r.machine ?? "",
                dept = r.dept.ToString(),
                part = r.dummy_tracking_part ?? "",
                lot = r.dummy_tracking_lot ?? "",
                qty = r.dummy_tracking_qty,
                adjuster_name = ResolveName(r.dummy_tracking_adjuster_id),
                operator_name = ResolveName(r.dummy_tracking_operator_id),
                result = r.dummy_tracking_result,
                status = r.dummy_tracking_status,
                approved_by_name = r.dummy_tracking_approved_by != null ? ResolveName(r.dummy_tracking_approved_by) : null
            }).ToList();

            return new DummyTrackingDatatableResponse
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
                return new DummyTrackingDatatableResponse { success = false, message = ex.Message };
            }
        }
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.ScrapRecorder;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Controllers.Api
{
    [Route("api/scrap")]
    [ApiController]
    public class ScrapRecorderApiController : ControllerBase
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;
        private readonly IDataTableService _dataTableService;

        public ScrapRecorderApiController(
            S1DigitalizeDBContext s1context,
            ApplicationDBContext tigercontext,
            IDataTableService dataTableService)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
            _dataTableService = dataTableService;
        }

        [HttpGet("datatable")]
        public IActionResult GetScrapData(
            string status = "pending",
            int page = 1,
            int pageSize = 10,
            string sortCol = "scrap_id",
            string sortDir = "desc",
            string? fromDate = null,
            string? toDate = null,
            string? fromTime = null,
            string? toTime = null,
            string? dept = null,
            int? machineId = null,
            string? empId = null,
            string? category = null,
            string? partName = null,
            string? reason = null,
            string? recorderName = null,
            string? checkerName = null,
            string? searchText = null,
            string? isDiscard = null)
        {
            try
            {
                if (!Enum.TryParse<scrap_status>(status, true, out var statusType))
                {
                    return BadRequest(new { success = false, message = "Invalid status" });
                }

                var query = ApplyFilters(
                    _s1context.TrnScrap.AsNoTracking().Where(s => s.scrap_status == statusType),
                    fromDate, toDate, fromTime, toTime, dept, machineId, empId, category, partName, reason, recorderName, checkerName, searchText, isDiscard);

                var result = _dataTableService.Query(query, page, pageSize, sortCol, sortDir);
                var scraps = result.Data;

                // Get machine names
                var wcIds = scraps.Select(s => s.map_work_center_id).Distinct().ToList();
                var machines = _s1context.MasMapWorkCenter
                    .Where(m => wcIds.Contains(m.map_work_center_id))
                    .ToDictionary(m => m.map_work_center_id, m => new { m.map_work_center_machine, m.map_work_center_dept });

                // Get employee names
                var empCodes = scraps.Select(s => s.scrap_emp_id)
                    .Union(scraps.Where(s => !string.IsNullOrEmpty(s.scrap_emp_id_checker)).Select(s => s.scrap_emp_id_checker!))
                    .Distinct()
                    .ToList();
                var employees = _tigercontext.PNT_Person
                    .Where(p => p.PersonCode != null && empCodes.Contains(p.PersonCode))
                    .ToDictionary(p => p.PersonCode!, p => (p.FnameE + " " + p.LnameE).Trim());

                var culture = System.Globalization.CultureInfo.InvariantCulture;
                var data = scraps.Select(s => new
                {
                    scrap_id = s.scrap_id,
                    scrap_date = s.scrap_date.ToString("dd MMM yy HH:mm", culture),
                    scrap_status = s.scrap_status.ToString(),
                    dept = machines.ContainsKey(s.map_work_center_id) ? machines[s.map_work_center_id].map_work_center_dept.ToString() : "",
                    machine = machines.ContainsKey(s.map_work_center_id) ? machines[s.map_work_center_id].map_work_center_machine : "",
                    scrap_category = s.scrap_category.ToString(),
                    scrap_part = s.scrap_part,
                    scrap_lot = s.scrap_lot,
                    scrap_woc = s.scrap_woc,
                    scrap_total_weight = s.scrap_total_weight?.ToString("F2") ?? "",
                    scrap_tare_weight = s.scrap_tare_weight?.ToString("F2") ?? "",
                    scrap_tray_weight = s.scrap_tray_weight?.ToString("F2") ?? "",
                    scrap_weight = s.scrap_weight?.ToString("F2") ?? "",
                    scrap_ng_weight = s.scrap_ng_weight?.ToString("F2") ?? "",
                    scrap_ng_quantity = s.scrap_ng_quantity?.ToString("F0") ?? "",
                    scrap_reason = s.scrap_reason,
                    scrap_container_id = s.scrap_container_id,
                    scrap_remark = s.scrap_remark,
                    recorder_name = employees.GetValueOrDefault(s.scrap_emp_id) ?? s.created_by ?? "Unknown",
                    checker_name = !string.IsNullOrEmpty(s.scrap_emp_id_checker) ? employees.GetValueOrDefault(s.scrap_emp_id_checker) ?? "" : "",
                    scrap_image_entry = s.scrap_image_entry,
                    scrap_isdiscard = s.scrap_isdiscard,
                    scrap_ng_discard_date = s.scrap_ng_discard_date?.ToString("dd MMM yy HH:mm", culture),
                    scrap_memo = s.scrap_memo,
                    created_date = s.created_date.ToString("dd MMM yy HH:mm", culture),
                    modified_date = s.modified_date?.ToString("dd MMM yy HH:mm", culture)
                }).ToList();

                return Ok(new
                {
                    success = true,
                    data,
                    totalCount = result.TotalCount,
                    page,
                    pageSize,
                    totalPages = result.TotalPages,
                    sortCol,
                    sortDir
                });
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "An error occurred while processing your request." });
            }
        }

        [HttpPost("update-memo")]
        public async Task<IActionResult> UpdateMemo([FromBody] UpdateMemoRequest request)
        {
            if (request.Ids == null || request.Ids.Count == 0)
                return BadRequest(new { success = false, message = "No IDs provided." });

            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId) ?? string.Empty;
            var person = await _tigercontext.PNT_Person
                .Where(p => p.PersonCode == employeeId)
                .Select(p => new { p.FnameE, p.LnameE })
                .FirstOrDefaultAsync();
            var empName = person != null ? $"{person.FnameE} {person.LnameE}".Trim() : employeeId;

            var scraps = _s1context.TrnScrap.Where(s => request.Ids.Contains(s.scrap_id)).ToList();
            foreach (var scrap in scraps)
            {
                scrap.scrap_memo = string.IsNullOrWhiteSpace(request.Memo) ? null : request.Memo;
                scrap.modified_date = DateTimeHelper.NowUnspecified;
                scrap.modified_by = empName;
            }
            await _s1context.SaveChangesAsync();
            return Ok(new { success = true, updated = scraps.Count });
        }

        public class UpdateMemoRequest
        {
            public List<int> Ids { get; set; } = new();
            public string? Memo { get; set; }
        }

        [HttpGet("summary")]
        public IActionResult GetSummary(
            string? fromDate = null,
            string? toDate = null,
            string? fromTime = null,
            string? toTime = null,
            string? dept = null,
            int? machineId = null,
            string? empId = null,
            string? category = null,
            string? partName = null,
            string? reason = null,
            string? recorderName = null,
            string? checkerName = null,
            string? searchText = null,
            string? isDiscard = null)
        {
            try
            {
                var query = ApplyFilters(_s1context.TrnScrap.AsNoTracking(), fromDate, toDate, fromTime, toTime, dept, machineId, empId, category, partName, reason, recorderName, checkerName, searchText, isDiscard);

                var totalRecord = query.Count();
                var totalNGWeight = query.Where(s => s.scrap_category == scrap_category.NG).Sum(s => s.scrap_weight ?? 0);
                var totalScrapWeight = query.Where(s => s.scrap_category == scrap_category.Scrap).Sum(s => s.scrap_weight ?? 0);
                var totalKheeWeight = query.Where(s => s.scrap_category == scrap_category.ขี้กลึง).Sum(s => s.scrap_weight ?? 0);
                var totalWeight = query.Sum(s => s.scrap_weight ?? 0);

                return Ok(new
                {
                    success = true,
                    totalRecord,
                    totalNGWeight = totalNGWeight.ToString("F2"),
                    totalScrapWeight = totalScrapWeight.ToString("F2"),
                    totalKheeWeight = totalKheeWeight.ToString("F2"),
                    totalWeight = totalWeight.ToString("F2")
                });
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "An error occurred." });
            }
        }

        private IQueryable<TrnScrapModel> ApplyFilters(
            IQueryable<TrnScrapModel> query,
            string? fromDate, string? toDate, string? fromTime, string? toTime,
            string? dept, int? machineId,
            string? empId, string? category, string? partName, string? reason,
            string? recorderName = null, string? checkerName = null, string? searchText = null, string? isDiscard = null)
        {
            if (!string.IsNullOrEmpty(fromDate) && DateTime.TryParse(fromDate, out var fromD))
            {
                var fromDt = fromD.Date;
                if (!string.IsNullOrEmpty(fromTime) && TimeSpan.TryParse(fromTime, out var fromTs))
                    fromDt = fromDt + fromTs;
                query = query.Where(s => s.scrap_date >= fromDt);
            }

            if (!string.IsNullOrEmpty(toDate) && DateTime.TryParse(toDate, out var toD))
            {
                var toDt = toD.Date;
                if (!string.IsNullOrEmpty(toTime) && TimeSpan.TryParse(toTime, out var toTs))
                    toDt = toDt + toTs;
                else
                    toDt = toDt.AddDays(1).AddTicks(-1); // end of day if no time specified
                query = query.Where(s => s.scrap_date <= toDt);
            }

            if (!string.IsNullOrEmpty(dept))
            {
                var deptEnum = Enum.Parse<scrap_dept>(dept);
                var deptMachineIds = _s1context.MasMapWorkCenter
                    .Where(m => m.map_work_center_dept == deptEnum)
                    .Select(m => m.map_work_center_id)
                    .ToList();
                query = query.Where(s => deptMachineIds.Contains(s.map_work_center_id));
            }

            if (machineId.HasValue)
                query = query.Where(s => s.map_work_center_id == machineId.Value);

            if (!string.IsNullOrEmpty(category) && Enum.TryParse<scrap_category>(category, true, out var cat))
                query = query.Where(s => s.scrap_category == cat);

            if (!string.IsNullOrEmpty(partName))
                query = query.Where(s => s.scrap_part.Contains(partName));

            if (!string.IsNullOrEmpty(reason))
                query = query.Where(s => s.scrap_reason.Contains(reason));

            if (!string.IsNullOrEmpty(empId))
                query = query.Where(s => s.scrap_emp_id == empId);

            if (!string.IsNullOrEmpty(recorderName))
            {
                var matchingEmpIds = _tigercontext.PNT_Person
                    .Where(p => p.PersonCode != null && (p.FnameE + " " + p.LnameE).Contains(recorderName))
                    .Select(p => p.PersonCode!)
                    .ToList();
                query = query.Where(s => matchingEmpIds.Contains(s.scrap_emp_id));
            }

            if (!string.IsNullOrEmpty(checkerName))
            {
                var matchingCheckerIds = _tigercontext.PNT_Person
                    .Where(p => p.PersonCode != null && (p.FnameE + " " + p.LnameE).Contains(checkerName))
                    .Select(p => p.PersonCode!)
                    .ToList();
                query = query.Where(s => s.scrap_emp_id_checker != null && matchingCheckerIds.Contains(s.scrap_emp_id_checker));
            }

            if (!string.IsNullOrWhiteSpace(isDiscard) && bool.TryParse(isDiscard, out var isDiscardBool))
                query = query.Where(s => s.scrap_isdiscard == isDiscardBool);

            if (!string.IsNullOrWhiteSpace(searchText))
            {
                var matchingMachineIds = _s1context.MasMapWorkCenter
                    .Where(m => m.map_work_center_machine.Contains(searchText))
                    .Select(m => m.map_work_center_id)
                    .ToList();

                var matchingEmpIds = _tigercontext.PNT_Person
                    .Where(p => p.PersonCode != null && (p.FnameE + " " + p.LnameE).Contains(searchText))
                    .Select(p => p.PersonCode!)
                    .ToList();

                bool hasCatMatch = Enum.TryParse<scrap_category>(searchText, true, out var searchCat);
                bool hasIdMatch = int.TryParse(searchText, out var searchId);

                query = query.Where(s =>
                    (s.scrap_part != null && s.scrap_part.Contains(searchText)) ||
                    (s.scrap_lot != null && s.scrap_lot.Contains(searchText)) ||
                    (s.scrap_woc != null && s.scrap_woc.Contains(searchText)) ||
                    (s.scrap_reason != null && s.scrap_reason.Contains(searchText)) ||
                    (s.scrap_container_id != null && s.scrap_container_id.Contains(searchText)) ||
                    (s.scrap_remark != null && s.scrap_remark.Contains(searchText)) ||
                    (s.scrap_memo != null && s.scrap_memo.Contains(searchText)) ||
                    (hasCatMatch && s.scrap_category == searchCat) ||
                    (hasIdMatch && s.scrap_id == searchId) ||
                    matchingMachineIds.Contains(s.map_work_center_id) ||
                    matchingEmpIds.Contains(s.scrap_emp_id));
            }

            return query;
        }

        [HttpGet("report")]
        public IActionResult GetScrapReport(
            string? fromDate = null,
            string? toDate = null,
            string? fromTime = null,
            string? toTime = null,
            string? dept = null,
            int? machineId = null,
            string? category = null,
            string? partName = null,
            string? reason = null,
            string? recorderName = null)
        {
            try
            {
                var query = ApplyFilters(
                    _s1context.TrnScrap.AsNoTracking(),
                    fromDate, toDate, fromTime, toTime, dept, machineId, null, category, partName, reason, recorderName);

                var scraps = query.ToList();

                bool IsValid(string? s) => !string.IsNullOrEmpty(s) && s != "-";

                // Machine lookup
                var wcIds = scraps.Select(s => s.map_work_center_id).Distinct().ToList();
                var machines = _s1context.MasMapWorkCenter
                    .Where(m => wcIds.Contains(m.map_work_center_id))
                    .ToDictionary(m => m.map_work_center_id, m => new { m.map_work_center_machine, m.map_work_center_dept });

                // Summary
                var ngScraps = scraps.Where(s => s.scrap_category == scrap_category.NG).ToList();
                var scrapScraps = scraps.Where(s => s.scrap_category == scrap_category.Scrap).ToList();
                var kheeScraps = scraps.Where(s => s.scrap_category == scrap_category.ขี้กลึง).ToList();
                var totalNGCount = ngScraps.Count;
                var totalNGWeight = ngScraps.Sum(s => s.scrap_total_weight ?? 0);
                var totalNGQty = ngScraps.Sum(s => s.scrap_ng_quantity ?? 0);
                var totalScrapCount = scrapScraps.Count;
                var totalScrapWeight = scrapScraps.Sum(s => s.scrap_total_weight ?? 0);
                var totalKheeCount = kheeScraps.Count;

                // Weight by date per category
                var weightByDate = scraps
                    .GroupBy(s => new { Date = s.scrap_date.Date, s.scrap_category })
                    .Select(g => new { date = g.Key.Date.ToString("yyyy-MM-dd"), category = g.Key.scrap_category.ToString(), weight = g.Sum(s => s.scrap_weight ?? 0) })
                    .OrderBy(x => x.date)
                    .ToList();

                // Weight by dept per category
                var weightByDept = scraps
                    .GroupBy(s => new { Dept = machines.ContainsKey(s.map_work_center_id) ? machines[s.map_work_center_id].map_work_center_dept.ToString() : "Unknown", s.scrap_category })
                    .Select(g => new { dept = g.Key.Dept, category = g.Key.scrap_category.ToString(), weight = g.Sum(s => s.scrap_weight ?? 0) })
                    .ToList();

                // Top 10 weight by machine per category
                var weightByMachine = scraps
                    .GroupBy(s => new { Machine = machines.ContainsKey(s.map_work_center_id) ? machines[s.map_work_center_id].map_work_center_machine : "Unknown", s.scrap_category })
                    .Where(g => g.Key.Machine != "ไม่มี")
                    .Select(g => new { machine = g.Key.Machine, category = g.Key.scrap_category.ToString(), weight = g.Sum(s => s.scrap_weight ?? 0) })
                    .ToList();

                // Top 10 weight by part per category
                var weightByPart = scraps
                    .Where(s => IsValid(s.scrap_part))
                    .GroupBy(s => new { s.scrap_part, s.scrap_category })
                    .Select(g => new { part = g.Key.scrap_part, category = g.Key.scrap_category.ToString(), weight = g.Sum(s => s.scrap_weight ?? 0) })
                    .ToList();

                // NG weight by part and date (for line chart)
                var ngPartByDate = scraps
                    .Where(s => s.scrap_category == scrap_category.NG && IsValid(s.scrap_part))
                    .GroupBy(s => new { Date = s.scrap_date.Date, s.scrap_part })
                    .Select(g => new { date = g.Key.Date.ToString("yyyy-MM-dd"), part = g.Key.scrap_part, weight = g.Sum(s => s.scrap_weight ?? 0) })
                    .OrderBy(x => x.date)
                    .ToList();

                // Total weight (scrap_total_weight) by dept
                var totalWeightByDept = scraps
                    .GroupBy(s => machines.ContainsKey(s.map_work_center_id) ? machines[s.map_work_center_id].map_work_center_dept.ToString() : "Unknown")
                    .Select(g => new { dept = g.Key, totalWeight = g.Sum(s => s.scrap_total_weight) })
                    .ToList();

                // NG quantity by machine
                var ngQtyByMachine = scraps
                    .Where(s => s.scrap_category == scrap_category.NG)
                    .GroupBy(s => machines.ContainsKey(s.map_work_center_id) ? machines[s.map_work_center_id].map_work_center_machine : "Unknown")
                    .Select(g => new { machine = g.Key, qty = g.Sum(s => s.scrap_ng_quantity ?? 0) })
                    .ToList();

                // NG quantity by part
                var ngQtyByPart = scraps
                    .Where(s => s.scrap_category == scrap_category.NG && IsValid(s.scrap_part))
                    .GroupBy(s => s.scrap_part)
                    .Select(g => new { part = g.Key, qty = g.Sum(s => s.scrap_ng_quantity ?? 0) })
                    .ToList();

                // Total weight by reason (NG)
                var ngWeightByReason = scraps
                    .Where(s => s.scrap_category == scrap_category.NG && IsValid(s.scrap_reason))
                    .GroupBy(s => s.scrap_reason)
                    .Select(g => new { reason = g.Key, totalWeight = g.Sum(s => s.scrap_total_weight) })
                    .ToList();

                // Total weight by reason (Scrap)
                var scrapWeightByReason = scraps
                    .Where(s => s.scrap_category == scrap_category.Scrap && IsValid(s.scrap_reason))
                    .GroupBy(s => s.scrap_reason)
                    .Select(g => new { reason = g.Key, totalWeight = g.Sum(s => s.scrap_total_weight) })
                    .ToList();

                // Total weight by reason (ขี้กลึง)
                var kheeWeightByReason = scraps
                    .Where(s => s.scrap_category == scrap_category.ขี้กลึง && IsValid(s.scrap_reason))
                    .GroupBy(s => s.scrap_reason)
                    .Select(g => new { reason = g.Key, totalWeight = g.Sum(s => s.scrap_total_weight) })
                    .ToList();

                // NG quantity by reason
                var ngQtyByReason = scraps
                    .Where(s => s.scrap_category == scrap_category.NG && IsValid(s.scrap_reason))
                    .GroupBy(s => s.scrap_reason)
                    .Select(g => new { reason = g.Key, qty = g.Sum(s => s.scrap_ng_quantity ?? 0) })
                    .ToList();

                return Ok(new
                {
                    success = true,
                    summary = new
                    {
                        totalNGCount,
                        totalNGWeight = totalNGWeight.ToString("F2"),
                        totalNGQty = totalNGQty.ToString("F0"),
                        totalScrapCount,
                        totalScrapWeight = totalScrapWeight.ToString("F2"),
                        totalKheeCount
                    },
                    weightByDate,
                    weightByDept,
                    weightByMachine,
                    weightByPart,
                    ngPartByDate,
                    totalWeightByDept,
                    ngQtyByMachine,
                    ngQtyByPart,
                    ngWeightByReason,
                    scrapWeightByReason,
                    kheeWeightByReason,
                    ngQtyByReason
                });
            }
            catch (Exception)
            {
                return StatusCode(500, new { success = false, message = "An error occurred." });
            }
        }

        [HttpPost("update-discard")]
        public async Task<IActionResult> UpdateDiscard([FromBody] UpdateDiscardRequest request)
        {
            try
            {
                var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId) ?? string.Empty;
                var person = await _tigercontext.PNT_Person
                    .Where(p => p.PersonCode == employeeId)
                    .Select(p => new { p.FnameE, p.LnameE })
                    .FirstOrDefaultAsync();
                var empName = person != null ? $"{person.FnameE} {person.LnameE}".Trim() : employeeId;

                var scraps = await _s1context.TrnScrap
                    .Where(s => request.ids.Contains(s.scrap_id))
                    .ToListAsync();

                foreach (var scrap in scraps)
                {
                    scrap.scrap_isdiscard = request.isDiscard;
                    scrap.scrap_ng_discard_date = request.isDiscard ? DateTimeHelper.NowUnspecified : null;
                    scrap.modified_by = empName;
                    scrap.modified_date = DateTimeHelper.NowUnspecified;
                }

                await _s1context.SaveChangesAsync();
                return Ok(new { success = true, updated = scraps.Count });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }

    public class UpdateDiscardRequest
    {
        public List<int> ids { get; set; } = new();
        public bool isDiscard { get; set; }
    }
}

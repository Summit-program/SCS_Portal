using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Controllers
{
    public class RPAAFController : BaseController
    {
        private readonly IDataTableService _dataTableService;

        public RPAAFController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IDataTableService dataTableService)
            : base(config, tigercontext, s1context)
        {
            _dataTableService = dataTableService;
        }

        public IActionResult RpaAF()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }

        public IActionResult RpaAfDatatable(
            int page = 1,
            int pageSize = 10,
            string sortCol = "rpa_af_id",
            string sortDir = "desc",
            string? filename = null,
            string? invoiceNo = null,
            string? poNo = null,
            string? status = null,
            DateTime? dateFrom = null,
            DateTime? dateTo = null)
        {
            var query = _s1context.TrnRpaAF.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(filename))
                query = query.Where(r => r.rpa_af_filename != null && r.rpa_af_filename.Contains(filename));

            if (!string.IsNullOrWhiteSpace(invoiceNo))
                query = query.Where(r => r.rpa_af_invoice_no != null && r.rpa_af_invoice_no.Contains(invoiceNo));

            if (!string.IsNullOrWhiteSpace(poNo))
                query = query.Where(r => r.rpa_af_po_no != null && r.rpa_af_po_no.Contains(poNo));

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(r => r.rpa_af_status != null && r.rpa_af_status.Contains(status));

            if (dateFrom.HasValue)
                query = query.Where(r => r.created_date >= dateFrom.Value.Date);

            if (dateTo.HasValue)
                query = query.Where(r => r.created_date < dateTo.Value.Date.AddDays(1));

            var result = _dataTableService.Query(query, page, pageSize, sortCol, sortDir);

            return Json(new
            {
                success = true,
                data = result.Data.Select(r => new
                {
                    r.rpa_af_id,
                    r.rpa_af_filename,
                    r.rpa_af_invoice_no,
                    r.rpa_af_po_no,
                    r.rpa_af_status,
                    r.rpa_af_reason,
                    r.created_by,
                    created_date = r.created_date.ToString("yyyy-MM-dd HH:mm")
                }),
                result.TotalCount,
                result.TotalPages,
                result.Page,
                result.PageSize
            });
        }
    }
}

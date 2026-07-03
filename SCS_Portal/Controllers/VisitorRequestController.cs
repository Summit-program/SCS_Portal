using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Services.VisitorRequest;
using SCS_Portal.Services.VisitorRequest.Digest;
using SCS_Portal.Services.Dropdown;

namespace SCS_Portal.Controllers
{
    public class VisitorRequestController : BaseController
    {
        private readonly IVisitorRequestService _visitorService;
        private readonly IDigestService _digestService;
        private readonly IDropdownService _dropdownService;

        // Public ManageVisitorSecurity has no login; the guard's actions are stamped with this identity.
        private const string SecurityGuardIdentity = "Security guard";

        public VisitorRequestController(ApplicationDBContext tigercontext, IConfiguration config, S1DigitalizeDBContext s1context, IVisitorRequestService visitorService, IDigestService digestService, IDropdownService dropdownService)
            : base(config, tigercontext, s1context)
        {
            _visitorService = visitorService;
            _digestService = digestService;
            _dropdownService = dropdownService;
        }

        // Endpoint-level authorization for staff-only AJAX actions. OnActionExecuting only gates page
        // navigations (menu items), not these POST endpoints — so a staff action mirrors the permission of
        // its management page here. Returns true when the page is public/permissionless or the user holds it.
        private bool CanAccessPage(string view)
        {
            var code = _s1context.MasMenuItem
                .Where(i => i.menu_item_controller == "VisitorRequest" && i.menu_item_view == view)
                .Select(i => i.menu_item_permission_code)
                .FirstOrDefault();
            return HasPermission(code);   // HasPermission(null) == true
        }

        private static readonly object _noPerm = new { success = false, message = "You don't have permission for this action." };

        // SHE cascading dropdown tree (groups + items) for the Visitor Request project.
        public IActionResult SheDropdown() => Json(_dropdownService.GetTree("Visitor Request"));

        public IActionResult VisitorRequest(int? id)
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId)!;
            var vm = _visitorService.GetCreatePageData(employeeId);

            if (id.HasValue)
            {
                var edit = _visitorService.GetEditData(id.Value);
                if (edit == null)
                {
                    TempData["Error"] = "Request not found.";
                    return RedirectToAction("ManageVisitorApproval");
                }
                if (!edit.can_modify)
                {
                    TempData["Error"] = "This request can no longer be edited (already closed or the visit has ended).";
                    return RedirectToAction("ManageVisitorApproval");
                }
                vm.Edit = edit;
            }
            return View(vm);
        }

        // Cascading: responsible-person options for the chosen department.
        public IActionResult ResponsiblePersons(string dept)
            => Json(_visitorService.GetResponsiblePersonsByDept(dept ?? ""));

        public IActionResult ManageVisitorApproval()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }

        // ---- VisitorSecurity (Security gate: arrival + material gate) ----
        // Public by direct link: hidden from the menu for anyone without the permission,
        // but reachable by URL with no login/permission check (see BaseController.OnActionExecuting).
        public IActionResult ManageVisitorSecurity()
        {
            if (SetLoginNameInViewData())
                ViewData["HideNavbar"] = true;   // not logged in → render standalone (no app-bar chrome)
            return View();
        }

        // ---- VisitorSHE (Safety/Health/Environment: safety review + close) ----
        public IActionResult ManageVisitorSHE()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }

        // ---- VisitorClosure (job-closure lifecycle §6.7, 6.9: close visit / material return) ----
        public IActionResult ManageVisitorClosure()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }

        // ---- MyVisitor (same as closure, but scoped to the logged-in user's own requests) ----
        public IActionResult MyVisitor()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }

        // ---- RetroactiveReport (BR-T4: backdated-request statistics for HR feedback) ----
        public IActionResult RetroactiveReport()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            return View();
        }

        public IActionResult RetroactiveStats(string? dateFrom, string? dateTo)
            => Json(_visitorService.GetRetroactiveStats(dateFrom, dateTo));

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateVisitorRequest()
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var payloadJson = Request.Form["payload"].ToString();
            if (string.IsNullOrWhiteSpace(payloadJson))
                return Json(new { success = false, message = "No data submitted." });

            VisitorRequestCreateRequest? req;
            try
            {
                req = System.Text.Json.JsonSerializer.Deserialize<VisitorRequestCreateRequest>(
                    payloadJson, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                return Json(new { success = false, message = "Invalid request data." });
            }
            if (req == null) return Json(new { success = false, message = "Invalid request data." });

            var (success, message) = await _visitorService.CreateAsync(req, Request.Form.Files, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateVisitorRequest()
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var payloadJson = Request.Form["payload"].ToString();
            if (string.IsNullOrWhiteSpace(payloadJson))
                return Json(new { success = false, message = "No data submitted." });

            VisitorRequestEditRequest? req;
            try
            {
                req = System.Text.Json.JsonSerializer.Deserialize<VisitorRequestEditRequest>(
                    payloadJson, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                return Json(new { success = false, message = "Invalid request data." });
            }
            if (req == null || req.visitor_request_id <= 0)
                return Json(new { success = false, message = "Invalid request data." });

            var (success, message) = await _visitorService.UpdateAsync(req, Request.Form.Files, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelVisitorRequest(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message, notify) = await _visitorService.CancelAsync(id, employeeId);

            // Already-announced visit cancelled (approved + today + after 08:00) → email the cancellation too.
            // Best-effort: never fail the cancel on email error. (LINE was sent inside CancelAsync.)
            if (success && notify)
            {
                try
                {
                    var body = await _digestService.BuildCancellationEmailHtmlAsync(id);
                    var rcp = _visitorService.GetApprovalEmailRecipients(id);
                    if (rcp.To.Count > 0 && !string.IsNullOrWhiteSpace(body))
                    {
                        SendEmail("ผู้เกี่ยวข้องทุกท่าน", string.Join(",", rcp.To), string.Join(",", rcp.Cc),
                                  $"แจ้งยกเลิกผู้เข้ามาติดต่อ #{id}", body, "Visitor Request");
                    }
                }
                catch (Exception ex) { writeEventLog($"Visitor cancel email failed (#{id}): {ex.Message}"); }
            }

            return Json(new { success, message });
        }



        public IActionResult VisitorApprovalDatatable([FromQuery] VisitorDatatableParams p)
            => Json(_visitorService.GetDatatable(p));

        public IActionResult GetVisitorDetail(int id)
        {
            var detail = _visitorService.GetDetail(id);
            if (detail == null) return Json(new { success = false, message = "Request not found." });
            return Json(new { success = true, detail });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveVisitorRequest(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });
            if (!CanAccessPage("ManageVisitorApproval")) return Json(_noPerm);

            var (success, message) = await _visitorService.ApproveAsync(id, employeeId);

            // On approval, email the same LINE digest text. Best-effort: never fail the approval on email error.
            if (success)
            {
                try
                {
                    var body = await _digestService.BuildApprovalEmailHtmlAsync(id);
                    var rcp = _visitorService.GetApprovalEmailRecipients(id);
                    if (rcp.To.Count > 0 && !string.IsNullOrWhiteSpace(body))
                    {
                        SendEmail("ผู้เกี่ยวข้องทุกท่าน", string.Join(",", rcp.To), string.Join(",", rcp.Cc),
                                  $"แจ้งผู้เข้ามาติดต่อ (อนุมัติแล้ว) #{id}", body, "Visitor Request");
                    }
                }
                catch (Exception ex) { writeEventLog($"Visitor approve email failed (#{id}): {ex.Message}"); }
            }

            return Json(new { success, message });
        }

        // Preview the on-approve reconfirm email in the browser — renders exactly like the real email.
        //   GET /VisitorRequest/PreviewApprovalEmail?id=123
        [HttpGet]
        public async Task<IActionResult> PreviewApprovalEmail(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Content("Session expired. Please login again.");

            var body = await _digestService.BuildApprovalEmailHtmlAsync(id);
            if (string.IsNullOrWhiteSpace(body))
                return Content($"No data for request #{id}.");

            var rcp = _visitorService.GetApprovalEmailRecipients(id);

            // preview-only banner (not part of the real email) so you can verify recipients too
            var banner = "<div style=\"max-width:650px;margin:0 auto 10px;padding:10px 14px;background:#fff3cd;border:1px solid #ffe69c;border-radius:4px;font-family:Calibri,Arial,sans-serif;font-size:13px;color:#664d03\">"
                       + "<strong>PREVIEW ONLY — not sent.</strong><br>"
                       + $"<strong>Subject:</strong> แจ้งผู้เข้ามาติดต่อ (อนุมัติแล้ว) #{id}<br>"
                       + $"<strong>TO ({rcp.To.Count}):</strong> {System.Net.WebUtility.HtmlEncode(string.Join(", ", rcp.To))}<br>"
                       + $"<strong>CC ({rcp.Cc.Count}):</strong> {System.Net.WebUtility.HtmlEncode(string.Join(", ", rcp.Cc))}"
                       + "</div>";

            return Content(banner + BuildEmailHtml("ผู้เกี่ยวข้องทุกท่าน", body), "text/html; charset=utf-8");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectVisitorRequest(int id, string reason)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });
            if (!CanAccessPage("ManageVisitorApproval")) return Json(_noPerm);

            var (success, message) = await _visitorService.RejectAsync(id, reason, employeeId);

            // §7.4c — notify the requester of the rejection (bilingual). Best-effort: never fail the reject on email error.
            if (success)
            {
                try
                {
                    var to = _visitorService.GetRequesterEmail(id);
                    if (!string.IsNullOrWhiteSpace(to))
                    {
                        var body = await _digestService.BuildRejectEmailHtmlAsync(id);
                        SendEmail("ผู้ขออนุญาต", to, "", $"ผลการพิจารณาคำขอผู้เข้ามาติดต่อ #{id}", body, "Visitor Request");
                    }
                }
                catch (Exception ex) { writeEventLog($"Visitor reject email failed (#{id}): {ex.Message}"); }
            }

            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveGaComment(int id, string? comment)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });
            if (!CanAccessPage("ManageVisitorApproval")) return Json(_noPerm);

            var (success, message) = await _visitorService.SaveGaCommentAsync(id, comment, employeeId);
            return Json(new { success, message });
        }

      

        public IActionResult GateDatatable([FromQuery] GateDatatableParams p)
            => Json(_visitorService.GetGateDatatable(p));

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetArrival(int id, string status, string? note)
        {
            // ManageVisitorSecurity is public (the guard uses it without logging in) — fall back to a fixed identity.
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) employeeId = SecurityGuardIdentity;

            var (success, message) = await _visitorService.SetArrivalAsync(id, status, note, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetMaterialGate(int id, string status, string? note)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _visitorService.SetMaterialGateAsync(id, status, note, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetMaterialOut(int id, string items)
        {
            // Shared with the public ManageVisitorSecurity page — fall back to a fixed identity when not logged in.
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId)) employeeId = SecurityGuardIdentity;

            List<MaterialOutCheckItem>? list;
            try
            {
                list = System.Text.Json.JsonSerializer.Deserialize<List<MaterialOutCheckItem>>(
                    items ?? "", new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                return Json(new { success = false, message = "Invalid request data." });
            }

            var (success, message) = await _visitorService.SetMaterialOutAsync(id, list ?? new(), employeeId);
            return Json(new { success, message });
        }

   

        public IActionResult ClosureDatatable([FromQuery] ClosureDatatableParams p)
            => Json(_visitorService.GetClosureDatatable(p));

        // MyVisitor: same query, but forced to the logged-in user's own requests (created_by).
        public async Task<IActionResult> MyVisitorDatatable([FromQuery] ClosureDatatableParams p)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new ClosureDatatableResponse { success = false });

            p.createdBy = await GetEmployeeNameAsync(employeeId);   // server-side scope; ignore any client value
            p.myRequests = true;                                    // all my statuses (active/history), not approved-only
            return Json(_visitorService.GetClosureDatatable(p));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CloseVisit(int id, string outcome)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _visitorService.CloseVisitAsync(id, outcome, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetSafety(int id, bool safetyRelated, string? actionsNote, bool safetyClosed)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });
            if (!CanAccessPage("ManageVisitorSHE")) return Json(_noPerm);

            var (success, message) = await _visitorService.SetSafetyAsync(id, safetyRelated, actionsNote, safetyClosed, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveVisitorSHE()
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });
            if (!CanAccessPage("ManageVisitorSHE")) return Json(_noPerm);

            var payloadJson = Request.Form["payload"].ToString();
            if (string.IsNullOrWhiteSpace(payloadJson))
                return Json(new { success = false, message = "No data submitted." });

            VisitorSheSaveRequest? req;
            try
            {
                req = System.Text.Json.JsonSerializer.Deserialize<VisitorSheSaveRequest>(
                    payloadJson, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                return Json(new { success = false, message = "Invalid request data." });
            }
            if (req == null || req.visitor_request_id <= 0)
                return Json(new { success = false, message = "Invalid request data." });

            var (success, message) = await _visitorService.SaveSheAsync(req, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CloseSafety(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });
            if (!CanAccessPage("ManageVisitorSHE")) return Json(_noPerm);

            var (success, message) = await _visitorService.CloseSafetyAsync(id, employeeId);
            return Json(new { success, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CloseMaterialReturn(int id)
        {
            var employeeId = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            if (string.IsNullOrEmpty(employeeId))
                return Json(new { success = false, message = "Session expired. Please login again." });

            var (success, message) = await _visitorService.CloseMaterialReturnAsync(id, employeeId);
            return Json(new { success, message });
        }

        // Manual digest runner for testing.
        //   /VisitorRequest/RunDigest                       -> preview today (nothing sent)
        //   /VisitorRequest/RunDigest?date=2026-06-17       -> preview that date
        //   /VisitorRequest/RunDigest?preview=false         -> actually send (dry-run logs if LINE not configured)
        public async Task<IActionResult> RunDigest(string? date, bool preview = true)
        {
            var target = DateTime.TryParse(date, out var d) ? d : DateTime.Now;
            var result = await _digestService.RunAsync(target, preview);
            return Json(result);
        }
    }
}

using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        // Excel export of the All Requests View. Two sheets:
        //   "All Requests" — one row per request, every raw request field (real dates, TRUE/FALSE booleans).
        //   "Materials"    — one row per material item, incl. its in/out Direction (the per-item detail
        //                    that the request-level rollups can't express).
        // Reuses ApplyAllRequestsFilters so it honours the exact same filters (status / job / dept /
        // date-range / search) the user sees on screen.
        public (byte[] bytes, string fileName) ExportAllRequestsExcel(AllRequestsDatatableParams p)
        {
            var rows = ApplyAllRequestsFilters(_s1context.TrnVisitorRequest.AsNoTracking(), p)
                .OrderByDescending(r => r.visitor_request_visit_date)
                .ToList();
            var reqIds = rows.Select(r => r.visitor_request_id).ToList();

            void WriteHeader(IXLWorksheet sheet, string[] hdrs)
            {
                for (int i = 0; i < hdrs.Length; i++)
                {
                    var cell = sheet.Cell(1, i + 1);
                    cell.Value = hdrs[i];
                    cell.Style.Font.Bold = true;
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F6FB2");
                    cell.Style.Font.FontColor = XLColor.White;
                }
            }

            using var wb = new XLWorkbook();

            // ===== Sheet 1: All Requests (one row per request) =====
            var ws = wb.Worksheets.Add("All Requests");
            var headers = new[]
            {
                // core request
                "Request ID", "Status", "Timing Type", "Backdated", "Requester", "Requester Email",
                "Department", "Company", "Responsible Person", "Purpose", "Purpose Detail", "Visit Date", "Time In", "Time Out",
                "Num People", "Enters Production", "Production Reason", "Approver Email",
                // approval
                "Approved By", "Approved Datetime", "Reject Reason", "Notified LINE",
                // arrival
                "Arrival Status", "Arrival Note",
                // job closure
                "Job Closed", "Close Outcome", "Closed By", "Closed Datetime",
                // safety (SHE)
                "Safety Related", "Safety Actions Note", "Safety Closed", "Safety Closed By", "Safety Closed Time",
                // misc / audit  (material detail now lives on the Materials sheet)
                "GA Comment", "Created By", "Created Date", "Modified By", "Modified Date"
            };
            WriteHeader(ws, headers);

            int rowIdx = 2;
            foreach (var r in rows)
            {
                int c = 1;
                // core request
                ws.Cell(rowIdx, c++).Value = r.visitor_request_id;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_status;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_timing_type ?? "";                          // normal / urgent_same_day / retroactive (set at approval)
                ws.Cell(rowIdx, c++).Value = r.visitor_request_visit_date < DateOnly.FromDateTime(r.created_date); // backdated: visit date before submit date
                ws.Cell(rowIdx, c++).Value = r.visitor_request_name;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_email;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_dept_code;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_company;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_responsible_person;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_purpose;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_purpose_detail ?? "";
                ws.Cell(rowIdx, c++).Value = r.visitor_request_visit_date.ToDateTime(TimeOnly.MinValue); // real date
                ws.Cell(rowIdx, c++).Value = r.visitor_request_time_in.ToString(@"hh\:mm");
                ws.Cell(rowIdx, c++).Value = r.visitor_request_time_out.ToString(@"hh\:mm");
                ws.Cell(rowIdx, c++).Value = r.visitor_request_num_people;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_enters_production;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_production_reason ?? "";
                ws.Cell(rowIdx, c++).Value = r.visitor_request_approver_email;
                // approval
                ws.Cell(rowIdx, c++).Value = r.visitor_request_approved_by ?? "";
                if (r.visitor_request_approved_datetime.HasValue) ws.Cell(rowIdx, c).Value = r.visitor_request_approved_datetime.Value;
                c++;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_reject_reason ?? "";
                ws.Cell(rowIdx, c++).Value = r.visitor_request_is_notified_line;
                // arrival
                ws.Cell(rowIdx, c++).Value = r.visitor_request_arrival_status ?? "";
                ws.Cell(rowIdx, c++).Value = r.visitor_request_arrival_note ?? "";
                // job closure
                ws.Cell(rowIdx, c++).Value = r.visitor_request_job_status;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_close_outcome ?? "";
                ws.Cell(rowIdx, c++).Value = r.visitor_request_closed_by ?? "";
                if (r.visitor_request_closed_datetime.HasValue) ws.Cell(rowIdx, c).Value = r.visitor_request_closed_datetime.Value;
                c++;
                // safety (SHE)
                ws.Cell(rowIdx, c++).Value = r.visitor_request_safety_related;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_safety_actions_note ?? "";
                ws.Cell(rowIdx, c++).Value = r.visitor_request_safety_closed;
                ws.Cell(rowIdx, c++).Value = r.visitor_request_safety_closed_by ?? "";
                if (r.visitor_request_safety_closed_time.HasValue) ws.Cell(rowIdx, c).Value = r.visitor_request_safety_closed_time.Value;
                c++;
                // misc / audit
                ws.Cell(rowIdx, c++).Value = r.visitor_request_ga_comment ?? "";
                ws.Cell(rowIdx, c++).Value = r.created_by ?? "";
                ws.Cell(rowIdx, c++).Value = r.created_date; // real datetime
                ws.Cell(rowIdx, c++).Value = r.modified_by ?? "";
                if (r.modified_date.HasValue) ws.Cell(rowIdx, c).Value = r.modified_date.Value;
                c++;
                rowIdx++;
            }

            // Real date/datetime number formats so Excel treats them as dates (sort/filter/pivot).
            ws.Column(12).Style.DateFormat.Format = "dd-mm-yyyy";        // Visit Date
            ws.Column(20).Style.DateFormat.Format = "dd-mm-yyyy hh:mm";  // Approved Datetime
            ws.Column(28).Style.DateFormat.Format = "dd-mm-yyyy hh:mm";  // Closed Datetime
            ws.Column(33).Style.DateFormat.Format = "dd-mm-yyyy hh:mm";  // Safety Closed Time
            ws.Column(36).Style.DateFormat.Format = "dd-mm-yyyy hh:mm";  // Created Date
            ws.Column(38).Style.DateFormat.Format = "dd-mm-yyyy hh:mm";  // Modified Date

            ws.Range(1, 1, Math.Max(1, rowIdx - 1), headers.Length).SetAutoFilter();
            ws.SheetView.FreezeRows(1);
            ws.Columns().AdjustToContents();

            // ===== Sheet 2: Materials (one row per material item) =====
            var materials = _s1context.TrnVisitorMaterial.AsNoTracking()
                .Where(m => reqIds.Contains(m.visitor_request_id))
                .OrderBy(m => m.visitor_request_id).ThenBy(m => m.visitor_material_id)
                .ToList();

            var mws = wb.Worksheets.Add("Materials");
            var mHeaders = new[]
            {
                "Request ID", "Material ID", "Item", "Category", "Model", "Qty", "Direction",
                "Expected Return", "Out-Check Status", "Out Note", "Checked-Out Datetime",
                "Is Returned", "Actual Return Datetime"
            };
            WriteHeader(mws, mHeaders);

            int mRow = 2;
            foreach (var m in materials)
            {
                int c = 1;
                mws.Cell(mRow, c++).Value = m.visitor_request_id;
                mws.Cell(mRow, c++).Value = m.visitor_material_id;
                mws.Cell(mRow, c++).Value = m.visitor_material_name;
                mws.Cell(mRow, c++).Value = m.visitor_material_category ?? "";
                mws.Cell(mRow, c++).Value = m.visitor_material_model ?? "";
                mws.Cell(mRow, c++).Value = m.visitor_material_qty;
                mws.Cell(mRow, c++).Value = m.visitor_material_direction;   // in / out
                if (m.visitor_material_expected_return_date.HasValue) mws.Cell(mRow, c).Value = m.visitor_material_expected_return_date.Value;
                c++;
                mws.Cell(mRow, c++).Value = m.visitor_material_out_status ?? "";   // match / mismatch / (blank = not checked)
                mws.Cell(mRow, c++).Value = m.visitor_material_out_note ?? "";
                if (m.visitor_material_checked_out_datetime.HasValue) mws.Cell(mRow, c).Value = m.visitor_material_checked_out_datetime.Value;
                c++;
                mws.Cell(mRow, c++).Value = m.visitor_material_is_returned;
                if (m.visitor_material_actual_return_datetime.HasValue) mws.Cell(mRow, c).Value = m.visitor_material_actual_return_datetime.Value;
                c++;
                mRow++;
            }

            mws.Column(8).Style.DateFormat.Format = "dd-mm-yyyy";         // Expected Return
            mws.Column(11).Style.DateFormat.Format = "dd-mm-yyyy hh:mm";  // Checked-Out Datetime
            mws.Column(13).Style.DateFormat.Format = "dd-mm-yyyy hh:mm";  // Actual Return Datetime

            mws.Range(1, 1, Math.Max(1, mRow - 1), mHeaders.Length).SetAutoFilter();
            mws.SheetView.FreezeRows(1);
            mws.Columns().AdjustToContents();

            using var ms = new System.IO.MemoryStream();
            wb.SaveAs(ms);

            var fileName = $"AllVisitorRequests_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
            return (ms.ToArray(), fileName);
        }
    }
}

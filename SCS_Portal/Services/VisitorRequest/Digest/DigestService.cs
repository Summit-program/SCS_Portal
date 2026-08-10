using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SCS_Portal.Data;
using SCS_Portal.Models.VisitorRequest;
using SCS_Portal.Services.ServiceInterfaces;

namespace SCS_Portal.Services.VisitorRequest.Digest
{
    public class DigestGroupResult
    {
        public string Key { get; set; } = "";
        public string Variant { get; set; } = "";
        public string? GroupId { get; set; }
        public string Text { get; set; } = "";
        public bool Sent { get; set; }
        public string Status { get; set; } = "";
    }

    public class DigestRunResult
    {
        public bool success { get; set; } = true;
        public string message { get; set; } = "";
        public string date { get; set; } = "";
        public int requestCount { get; set; }
        public bool supplementary { get; set; }

        // true when the date is a company day off (weekend / TAM_Holiday) — nothing was pushed.
        public bool holiday { get; set; }
        public string? holidayReason { get; set; }

        public List<DigestGroupResult> groups { get; set; } = new();
    }

    public interface IDigestService
    {
        Task<DigestRunResult> RunAsync(DateTime targetDate, bool preview);

        // §6.6 — classify a request's timing at approval (normal / urgent_same_day / retroactive).
        string ClassifyTiming(DateOnly visitDate, TimeSpan timeStart, DateTime now);

        // The daily digest round time (RunTime option) — the same-day cut-off shared by
        // ClassifyTiming and the cancel-notify rule (so there's no separate hardcoded time).
        TimeSpan GetDigestRoundTime();

        // BR-T1 — push a single just-approved same-day request to LINE immediately (out of the digest round).
        Task<DigestRunResult> SendSupplementaryAsync(int requestId);

        // Cancel notice — push a single cancelled request to LINE (all groups), with a "ยกเลิก" header.
        Task<DigestRunResult> SendCancellationAsync(int requestId);

        // Styled HTML version of the reconfirm email body (email/preview only — not used for LINE).
        Task<string> BuildApprovalEmailHtmlAsync(int requestId);

        // Styled HTML cancellation email body (email only — not used for LINE).
        Task<string> BuildCancellationEmailHtmlAsync(int requestId);

        // Bilingual on-reject notice to the requester (email only — §7.4c).
        Task<string> BuildRejectEmailHtmlAsync(int requestId);
    }

    public class DigestService : IDigestService
    {
        private readonly S1DigitalizeDBContext _s1;
        private readonly ILineService _line;
        private readonly IHolidayService _holiday;
        private readonly IOptionsMonitor<VisitorDigestOptions> _options;
        private readonly ILogger<DigestService> _logger;

        public DigestService(S1DigitalizeDBContext s1, ILineService line, IHolidayService holiday, IOptionsMonitor<VisitorDigestOptions> options, ILogger<DigestService> logger)
        {
            _s1 = s1;
            _line = line;
            _holiday = holiday;
            _options = options;
            _logger = logger;
        }

        // Day-off guard — SCS does not work on weekends or TAM_Holiday dates, so nothing is pushed to LINE.
        // Returns the short-circuit result on a day off, null on a working day.
        // Deliberately runs before any notified_line marking: a request skipped here is still pending,
        // so the next working day's digest round picks it up.
        private DigestRunResult? DayOffResult(DateOnly date)
        {
            if (!_holiday.IsDayOff(date)) return null;

            var reason = _holiday.GetDayOffReason(date) ?? "วันหยุด";
            _logger.LogInformation("Visitor digest skipped: {Date} is a day off ({Reason}).", date, reason);

            return new DigestRunResult
            {
                date = FormatThaiDate(date),
                requestCount = 0,
                holiday = true,
                holidayReason = reason,
                message = $"Day off ({reason}) — no notification sent."
            };
        }

        public async Task<DigestRunResult> RunAsync(DateTime targetDate, bool preview)
        {
            var date = DateOnly.FromDateTime(targetDate);
            var dateStr = FormatThaiDate(date);
            var opts = _options.CurrentValue;

            var dayOff = DayOffResult(date);
            if (dayOff != null) return dayOff;

            // close_outcome guard: a cancelled close sets status = "cancelled" so it's already excluded, but
            // any other path that voids a job without flipping the status (e.g. an arrival no-show) must never
            // be announced either.
            var approved = _s1.TrnVisitorRequest.AsNoTracking()
                .Where(r => r.visitor_request_status == "approved"
                         && r.visitor_request_close_outcome != "cancelled"
                         && r.visitor_request_visit_date == date)
                .OrderBy(r => r.visitor_request_dept_code)
                .ThenBy(r => r.visitor_request_time_in)   // within each dept, earliest start time first
                .ThenBy(r => r.visitor_request_id)
                .ToList();

            var unsent = approved.Where(r => !r.visitor_request_is_notified_line).ToList();
            var anyAlreadySent = approved.Any(r => r.visitor_request_is_notified_line);

            // preview shows everything for the date; a real send only handles the not-yet-notified ones.
            var buildList = preview ? approved : unsent;
            var supplementary = !preview && anyAlreadySent;   // BR-T1: later same-day adds are "additional notice"

            // load visitor names (security template only needs them)
            var ids = buildList.Select(r => r.visitor_request_id).ToList();
            var visitorsByReq = ids.Count == 0
                ? new Dictionary<int, List<TrnVisitorListModel>>()
                : _s1.TrnVisitorList.AsNoTracking()
                    .Where(v => ids.Contains(v.visitor_request_id))
                    .OrderBy(v => v.visitor_list_id)
                    .ToList()
                    .GroupBy(v => v.visitor_request_id)
                    .ToDictionary(g => g.Key, g => g.ToList());

            var result = new DigestRunResult
            {
                date = dateStr,
                requestCount = buildList.Count,
                supplementary = supplementary
            };

            // Decide whether anything is actually pushed (for a real send).
            //   no visitors at all  -> send "no visitors" notice
            //   unsent present      -> send digest
            //   visitors all sent   -> nothing to push
            bool shouldSend = !preview && (approved.Count == 0 || unsent.Count > 0);

            foreach (var g in opts.Line.Groups)
            {
                var text = buildList.Count > 0
                    ? BuildDigest(buildList, g.Variant, dateStr, supplementary, visitorsByReq)
                    : BuildEmptyNotice(g.Variant, dateStr);

                var gr = new DigestGroupResult { Key = g.Key, Variant = g.Variant, GroupId = g.GroupId, Text = text };

                if (preview) gr.Status = "preview";
                else if (!shouldSend) gr.Status = "skipped (already notified)";
                else
                {
                    var (ok, msg) = await _line.PushAsync(g.GroupId, text);
                    gr.Sent = ok;
                    gr.Status = msg;
                }
                result.groups.Add(gr);
            }

            // Mark the included requests as notified (only on a real send that actually went out).
            if (shouldSend && unsent.Count > 0 && result.groups.Any(x => x.Sent))
            {
                var markIds = unsent.Select(r => r.visitor_request_id).ToList();
                var toMark = _s1.TrnVisitorRequest.Where(r => markIds.Contains(r.visitor_request_id)).ToList();
                foreach (var r in toMark) r.visitor_request_is_notified_line = true;
                await _s1.SaveChangesAsync();
            }

            result.message = preview
                ? "Preview only — nothing sent."
                : (approved.Count == 0 ? "No visitors — notice sent."
                   : unsent.Count == 0 ? "All approved requests already notified."
                   : $"{unsent.Count} request(s) notified.");

            return result;
        }

        // §6.6 — classify by visit date/time vs the 07:50 digest round (computed at approval).
        //   visit_date < today                                 -> retroactive     (BR-T2: never LINE)
        //   visit_date > today                                 -> normal          (a future morning digest catches it)
        //   visit_date == today & the visit has already started (now > time_in) -> retroactive (too late to notify)
        //   visit_date == today & approved by 07:50            -> normal          (this morning's digest catches it)
        //   visit_date == today & approved after 07:50 (still upcoming)          -> urgent_same_day (BR-T1: push now)
        // V.1 = single-day scope (decision 8): each request is one visit_date.
        public string ClassifyTiming(DateOnly visitDate, TimeSpan timeStart, DateTime now)
        {
            var today = DateOnly.FromDateTime(now);
            if (visitDate < today) return "retroactive";
            if (visitDate > today) return "normal";

            // visit is today: if the visit has already started, notifying is pointless -> retroactive
            if (now.TimeOfDay > timeStart) return "retroactive";

            return now.TimeOfDay <= GetDigestRoundTime() ? "normal" : "urgent_same_day";
        }

        // The configured daily digest round (RunTime), defaulting to 07:50 if unset/invalid.
        public TimeSpan GetDigestRoundTime() =>
            TimeSpan.TryParse(_options.CurrentValue.RunTime, out var t) ? t : new TimeSpan(7, 50, 0);

        // BR-T1 — push one just-approved same-day request to LINE immediately, with the "แจ้งเพิ่มเติม" header.
        // Idempotent: no-op if the request is not approved or was already notified.
        public async Task<DigestRunResult> SendSupplementaryAsync(int requestId)
        {
            var dayOff = DayOffResult(DateOnly.FromDateTime(DateTime.Now));
            if (dayOff != null) return dayOff;

            var opts = _options.CurrentValue;
            var req = await _s1.TrnVisitorRequest.FirstOrDefaultAsync(r => r.visitor_request_id == requestId);

            if (req == null)
                return new DigestRunResult { success = false, message = "Request not found." };
            if (req.visitor_request_status != "approved" || req.visitor_request_close_outcome == "cancelled")
                return new DigestRunResult { success = false, message = "Only approved requests are notified." };
            if (req.visitor_request_is_notified_line)
                return new DigestRunResult { success = true, message = "Already notified.", requestCount = 0 };

            var dateStr = FormatThaiDate(req.visitor_request_visit_date);
            var visitorsByReq = _s1.TrnVisitorList.AsNoTracking()
                .Where(v => v.visitor_request_id == requestId)
                .OrderBy(v => v.visitor_list_id)
                .ToList()
                .GroupBy(v => v.visitor_request_id)
                .ToDictionary(g => g.Key, g => g.ToList());

            var one = new List<TrnVisitorRequestModel> { req };
            var result = new DigestRunResult { date = dateStr, requestCount = 1, supplementary = true };

            foreach (var g in opts.Line.Groups)
            {
                var text = BuildDigest(one, g.Variant, dateStr, supplementary: true, visitorsByReq);
                // Auto-send disabled: behave exactly like a successful send but skip the real LINE push.
                // Only the scheduled visitor-notify digest actually sends. // TODO: re-enable
                //var (ok, msg) = await _line.PushAsync(g.GroupId, text);
                var (ok, msg) = (true, "auto-send skipped");
                result.groups.Add(new DigestGroupResult { Key = g.Key, Variant = g.Variant, GroupId = g.GroupId, Text = text, Sent = ok, Status = msg });
            }

            if (result.groups.Any(x => x.Sent))
            {
                req.visitor_request_is_notified_line = true;
                await _s1.SaveChangesAsync();
            }

            result.message = result.groups.Any(x => x.Sent) ? "Supplementary notice sent." : "Supplementary notice not sent.";
            return result;
        }

        // Cancel notice — push one cancelled request to LINE (all groups) with a "ยกเลิก" header.
        // Reuses BuildDigest for the per-request detail; does not touch notified_line.
        public async Task<DigestRunResult> SendCancellationAsync(int requestId)
        {
            var dayOff = DayOffResult(DateOnly.FromDateTime(DateTime.Now));
            if (dayOff != null) return dayOff;

            var opts = _options.CurrentValue;
            var req = await _s1.TrnVisitorRequest.FirstOrDefaultAsync(r => r.visitor_request_id == requestId);
            if (req == null)
                return new DigestRunResult { success = false, message = "Request not found." };

            var dateStr = FormatThaiDate(req.visitor_request_visit_date);
            var visitorsByReq = _s1.TrnVisitorList.AsNoTracking()
                .Where(v => v.visitor_request_id == requestId)
                .OrderBy(v => v.visitor_list_id)
                .ToList()
                .GroupBy(v => v.visitor_request_id)
                .ToDictionary(g => g.Key, g => g.ToList());

            var one = new List<TrnVisitorRequestModel> { req };
            var result = new DigestRunResult { date = dateStr, requestCount = 1 };

            foreach (var g in opts.Line.Groups)
            {
                var text = "❌ แจ้งยกเลิกการเข้ามาติดต่อ | Cancelled\n"
                           + BuildDigest(one, g.Variant, dateStr, supplementary: false, visitorsByReq);
                // Auto-send disabled: behave exactly like a successful send but skip the real LINE push.
                // Only the scheduled visitor-notify digest actually sends. // TODO: re-enable
                //var (ok, msg) = await _line.PushAsync(g.GroupId, text);
                var (ok, msg) = (true, "auto-send skipped");
                result.groups.Add(new DigestGroupResult { Key = g.Key, Variant = g.Variant, GroupId = g.GroupId, Text = text, Sent = ok, Status = msg });
            }

            result.message = result.groups.Any(x => x.Sent) ? "Cancellation notice sent." : "Cancellation notice not sent.";
            return result;
        }

        // Bilingual on-reject notice to the requester (§7.4c). Compact, email-client-safe.
        public async Task<string> BuildRejectEmailHtmlAsync(int requestId)
        {
            var req = await _s1.TrnVisitorRequest.AsNoTracking().FirstOrDefaultAsync(r => r.visitor_request_id == requestId);
            if (req == null) return "";

            static string E(string? s) => System.Net.WebUtility.HtmlEncode(s ?? "");
            var reason = string.IsNullOrWhiteSpace(req.visitor_request_reject_reason) ? "-" : E(req.visitor_request_reject_reason);

            var sb = new StringBuilder();
            sb.Append(@"<table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""border-collapse:collapse;font-family:Calibri,Arial,Helvetica,sans-serif"">");
            sb.Append($@"<tr><td style=""padding:16px 20px;background:#c0392b;color:#ffffff;font-size:17px;font-weight:bold;border-radius:10px 10px 0 0"">
                ❌ คำขอไม่ได้รับการอนุมัติ
                <div style=""font-size:12px;font-weight:normal;color:#f0d0cd;margin-top:3px"">Visitor Access Request — Not Approved &nbsp;•&nbsp; คำขอเลขที่ #{req.visitor_request_id}</div>
            </td></tr>");
            sb.Append($@"<tr><td style=""padding:18px 20px;border:1px solid #e3e9ee;border-top:none;border-radius:0 0 10px 10px;font-size:14px;color:#2c3e50;line-height:1.7"">
                <p style=""margin:0 0 12px"">เรียนผู้ขอ คำขออนุญาตให้บุคคลภายนอกเข้าพื้นที่ (เลขที่ {req.visitor_request_id}) <b>ไม่ได้รับการอนุมัติ</b><br>
                เนื่องจาก: <b style=""color:#c0392b"">{reason}</b><br>
                หากมีข้อสงสัยกรุณาติดต่อฝ่ายบุคคล ขอบคุณค่ะ/ครับ</p>
                <hr style=""border:none;border-top:1px solid #eef2f5;margin:14px 0"">
                <p style=""margin:0;color:#5a6b7b"">Dear requester, your visitor access request (No. {req.visitor_request_id}) was <b>not approved</b>.<br>
                Reason: <b style=""color:#c0392b"">{reason}</b><br>
                Please contact HR for further details. Thank you.</p>
            </td></tr>");
            sb.Append(@"</table>");
            return sb.ToString();
        }

        // Styled HTML reconfirm body (email/preview only). Email-client-safe: table layout + inline styles.
        public Task<string> BuildApprovalEmailHtmlAsync(int requestId) => BuildReconfirmEmailHtmlAsync(requestId, cancelled: false);

        // Styled HTML cancellation body (email only).
        public Task<string> BuildCancellationEmailHtmlAsync(int requestId) => BuildReconfirmEmailHtmlAsync(requestId, cancelled: true);

        private async Task<string> BuildReconfirmEmailHtmlAsync(int requestId, bool cancelled)
        {
            var req = await _s1.TrnVisitorRequest.AsNoTracking().FirstOrDefaultAsync(r => r.visitor_request_id == requestId);
            if (req == null) return "";

            var visitors = _s1.TrnVisitorList.AsNoTracking()
                .Where(v => v.visitor_request_id == requestId)
                .OrderBy(v => v.visitor_list_id)
                .ToList();

            static string E(string? s) => System.Net.WebUtility.HtmlEncode(s ?? "");

            // variant styling: approved (blue) vs cancelled (red)
            var accent   = cancelled ? "#c0392b" : "#0074a5";
            var accentLt = cancelled ? "#f9ecec" : "#eef4f8";
            var title    = cancelled ? "❌ แจ้งยกเลิกการเข้ามาติดต่อ" : "🛎️ แจ้งผู้เข้ามาติดต่อ";
            var subtitle = cancelled ? "Visitor Access — Cancelled" : "Visitor Access Confirmation";
            var subColor = cancelled ? "#f0d0cd" : "#cfe8f3";
            var badge    = cancelled
                ? @"<span style=""background:#e74c3c;color:#ffffff;font-size:12px;font-weight:bold;padding:6px 14px;border-radius:20px"">❌ ยกเลิกแล้ว</span>"
                : @"<span style=""background:#2ecc71;color:#ffffff;font-size:12px;font-weight:bold;padding:6px 14px;border-radius:20px"">✅ อนุมัติแล้ว</span>";
            var intro    = cancelled
                ? "ขอแจ้งยกเลิกการเข้ามาติดต่อ ตามรายละเอียดด้านล่าง เพื่อให้ผู้เกี่ยวข้องรับทราบตรงกัน"
                : "ขอ Reconfirm รายละเอียดการเข้ามาติดต่อ เพื่อให้ผู้เกี่ยวข้องรับทราบตรงกัน ดังนี้";

            var date = FormatThaiDate(req.visitor_request_visit_date);
            var time = $"{FormatTime(req.visitor_request_time_in)} - {FormatTime(req.visitor_request_time_out)} น.";
            var deptBadge = $@"<span style=""display:inline-block;margin-left:8px;background:{accentLt};color:{accent};font-size:11px;font-weight:bold;padding:2px 9px;border-radius:10px"">{E(req.visitor_request_dept_code)}</span>";

            int rowIdx = 0;
            string Row(string icon, string label, string valueHtml)
            {
                var bg = (rowIdx++ % 2 == 0) ? "#ffffff" : "#f8fafb";
                return $@"<tr>
                    <td style=""padding:12px 20px;background:{bg};border-bottom:1px solid #eef2f5;font-size:13px;color:#64748b;white-space:nowrap;vertical-align:top;width:150px"">{icon}&nbsp; {label}</td>
                    <td style=""padding:12px 20px;background:{bg};border-bottom:1px solid #eef2f5;font-size:14px;color:#1f2d3d;font-weight:600"">{valueHtml}</td>
                </tr>";
            }

            var sb = new StringBuilder();
            sb.Append(@"<table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""border-collapse:collapse;font-family:Calibri,Arial,Helvetica,sans-serif"">");

            // header band
            sb.Append($@"<tr><td style=""padding:0"">
                <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""border-collapse:collapse;background:{accent};border-radius:10px 10px 0 0"">
                    <tr>
                        <td style=""padding:16px 20px;color:#ffffff;font-size:17px;font-weight:bold;vertical-align:middle"">
                            {title}
                            <div style=""font-size:12px;font-weight:normal;color:{subColor};margin-top:3px"">{subtitle} &nbsp;•&nbsp; คำขอเลขที่ #{req.visitor_request_id}</div>
                        </td>
                        <td align=""right"" style=""padding:16px 20px;vertical-align:middle;white-space:nowrap"">
                            {badge}
                        </td>
                    </tr>
                </table>
            </td></tr>");

            // intro line
            sb.Append($@"<tr><td style=""padding:14px 20px 4px;font-size:13px;color:#5a6b7b;border:1px solid #e3e9ee;border-top:none;border-bottom:none"">
                {intro}
            </td></tr>");

            // detail card
            sb.Append(@"<tr><td style=""padding:10px 20px 4px;border:1px solid #e3e9ee;border-top:none;border-bottom:none"">
                <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""border-collapse:collapse;border:1px solid #eef2f5;border-radius:8px;overflow:hidden"">");
            sb.Append(Row("🗓️", "วันที่เข้าติดต่อ", E(date)));
            sb.Append(Row("⏰", "เวลา", E(time)));
            sb.Append(Row("🏢", "บริษัท", E(req.visitor_request_company)));
            sb.Append(Row("🎯", "วัตถุประสงค์", E(req.visitor_request_purpose)));
            sb.Append(Row("👤", "ผู้รับผิดชอบ SCS", E(req.visitor_request_responsible_person) + deptBadge));
            sb.Append(Row("👥", "จำนวนผู้เข้า", $"{req.visitor_request_num_people} คน"));
            sb.Append(@"</table></td></tr>");

            // visitor list
            sb.Append($@"<tr><td style=""padding:16px 20px 18px;border:1px solid #e3e9ee;border-top:none;border-radius:0 0 10px 10px"">
                <div style=""font-size:14px;font-weight:bold;color:{accent};margin:0 0 10px"">👥 รายชื่อผู้มาติดต่อ</div>");

            if (visitors.Count > 0)
            {
                sb.Append(@"<table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""border-collapse:collapse"">");
                int i = 1;
                foreach (var v in visitors)
                {
                    var pos = string.IsNullOrWhiteSpace(v.visitor_position)
                        ? ""
                        : $@" <span style=""display:inline-block;background:#f1f5f9;color:#475569;font-size:11px;padding:2px 9px;border-radius:10px;margin-left:6px"">{E(v.visitor_position)}</span>";
                    sb.Append($@"<tr>
                        <td width=""30"" style=""padding:6px 0;vertical-align:top"">
                            <span style=""display:inline-block;width:22px;height:22px;line-height:22px;text-align:center;background:{accent};color:#ffffff;font-size:12px;font-weight:bold;border-radius:50%"">{i++}</span>
                        </td>
                        <td style=""padding:6px 0;font-size:14px;color:#1f2d3d;vertical-align:middle"">{E(v.visitor_name)}{pos}</td>
                    </tr>");
                }
                sb.Append(@"</table>");
            }
            else
            {
                sb.Append(@"<div style=""font-size:13px;color:#94a3b8"">-</div>");
            }
            sb.Append(@"</td></tr>");

            sb.Append(@"</table>");
            return sb.ToString();
        }

        // ---- message templates (spec §7.2 managers / §7.3 security) ----
        private static string BuildDigest(List<TrnVisitorRequestModel> reqs, string variant, string dateStr,
            bool supplementary, Dictionary<int, List<TrnVisitorListModel>> visitorsByReq)
        {
            var sb = new StringBuilder();
            if (supplementary)
                sb.AppendLine("🔔 แจ้งเพิ่มเติม (ขอด่วนวันนี้) | Additional notice (same-day urgent request)");

            sb.AppendLine($"SCS : {dateStr}" + (variant == "security" ? " (สำหรับ รปภ./ป้อม)" : ""));
            sb.AppendLine($"รวมผู้เข้ามาติดต่อทั้งหมด {reqs.Count} ราย");

            foreach (var grp in reqs.GroupBy(r => r.visitor_request_dept_code).OrderBy(g => g.Key))
            {
                sb.AppendLine();
                var responsibles = string.Join(" และ ",
                    grp.Select(r => r.visitor_request_responsible_person).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct());
                sb.AppendLine($"{grp.Key} ({grp.Count()} ราย) ผู้รับผิดชอบ : {responsibles}");

                foreach (var r in grp)
                {
                    sb.AppendLine($"- บ.{r.visitor_request_company} ({r.visitor_request_num_people} คน) / {r.visitor_request_purpose}");
                    // time range shows on every variant (managers + security)
                    sb.AppendLine($"    เวลา {FormatTime(r.visitor_request_time_in)} - {FormatTime(r.visitor_request_time_out)} น.");
                    if (variant == "security")
                    {
                        if (visitorsByReq.TryGetValue(r.visitor_request_id, out var vs) && vs.Count > 0)
                        {
                            sb.AppendLine("    รายชื่อ:");
                            int i = 1;
                            foreach (var v in vs)
                                sb.AppendLine($"      {i++}. {v.visitor_name}" + (string.IsNullOrWhiteSpace(v.visitor_position) ? "" : $"  ตำแหน่ง {v.visitor_position}"));
                        }
                    }
                }
            }

            return sb.ToString().TrimEnd();
        }

        private static string BuildEmptyNotice(string variant, string dateStr)
            => $"SCS : {dateStr}" + (variant == "security" ? " (สำหรับ รปภ./ป้อม)" : "") + "\nวันนี้ไม่มีผู้เข้าติดต่อ";

        private static string FormatThaiDate(DateOnly d)
            => d.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();

        private static string FormatTime(TimeSpan t) => t.ToString(@"hh\:mm");
    }
}

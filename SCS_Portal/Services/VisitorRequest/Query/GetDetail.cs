using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.VisitorRequest
{
    public class VisitorDetailVisitor
    {
        public string name { get; set; } = "";
        public string? position { get; set; }
    }

    public class VisitorDetailMaterial
    {
        public int material_id { get; set; }
        public string name { get; set; } = "";
        public string? category { get; set; }
        public string? model { get; set; }
        public int qty { get; set; }
        public string direction { get; set; } = "";
        public string? image { get; set; }
        public string? expected_return_date { get; set; }
        public bool is_returned { get; set; }
        // security OUT check
        public string? out_status { get; set; }
        public string? out_note { get; set; }
        public string? checked_out_datetime { get; set; }
    }

    public class VisitorSheData
    {
        public bool? is_related { get; set; }
        public bool? is_used_to_work { get; set; }
        public string? work_type { get; set; }
        public string? work_type_other { get; set; }
        public bool chk_equipment_brought { get; set; }
        public bool chk_cert_height { get; set; }
        public bool chk_health_check { get; set; }
        public bool chk_cert_crane { get; set; }
    }

    public class VisitorDetail
    {
        public int visitor_request_id { get; set; }
        public string requester_name { get; set; } = "";
        public string requester_email { get; set; } = "";
        public string dept_code { get; set; } = "";
        public string responsible_person { get; set; } = "";
        public string company { get; set; } = "";
        public string visit_date { get; set; } = "";
        public string time_in { get; set; } = "";
        public string time_out { get; set; } = "";
        public int num_people { get; set; }
        public bool enters_production { get; set; }
        public string? production_reason { get; set; }
        public string purpose { get; set; } = "";
        public string? purpose_detail { get; set; }
        public string approver_email { get; set; } = "";
        public string status { get; set; } = "";
        public bool can_modify { get; set; }   // edit/cancel allowed (active + visit not ended)
        public string? approved_by { get; set; }
        public string? reject_reason { get; set; }
        public bool has_material_takeout { get; set; }
        // job-closure lifecycle (used by gate / safety / close pages)
        public string? arrival_status { get; set; }
        public string? arrival_note { get; set; }
        public string? material_gate_status { get; set; }
        public string? material_gate_note { get; set; }
        public bool safety_related { get; set; }
        public string? safety_actions_note { get; set; }
        public bool safety_closed { get; set; }
        public string? close_outcome { get; set; }
        public string? closed_by { get; set; }
        public bool material_returned_closed { get; set; }
        public bool job_status { get; set; }
        public string? ga_comment { get; set; }
        // extra fields for the admin full-detail view
        public string? timing_type { get; set; }        // normal / urgent_same_day / retroactive
        public bool backdated { get; set; }              // visit date before submit date
        public string? approved_datetime { get; set; }
        public bool is_notified_line { get; set; }
        public string? closed_datetime { get; set; }
        public string? safety_closed_by { get; set; }
        public string? safety_closed_time { get; set; }
        public string? created_by { get; set; }
        public string created_date { get; set; } = "";
        public string? modified_by { get; set; }
        public string? modified_date { get; set; }
        public List<VisitorDetailVisitor> visitors { get; set; } = new();
        public List<VisitorDetailMaterial> materials { get; set; } = new();
        public VisitorSheData? she { get; set; }   // SHE checklist snapshot (null if not saved yet)
    }

    public partial class VisitorRequestService
    {
        public VisitorDetail? GetDetail(int id)
        {
            var r = _s1context.TrnVisitorRequest.AsNoTracking()
                .FirstOrDefault(x => x.visitor_request_id == id);
            if (r == null) return null;

            return new VisitorDetail
            {
                visitor_request_id = r.visitor_request_id,
                requester_name     = r.visitor_request_name,
                requester_email    = r.visitor_request_email,
                dept_code          = r.visitor_request_dept_code,
                responsible_person = r.visitor_request_responsible_person,
                company            = r.visitor_request_company,
                visit_date         = FormatDate(r.visitor_request_visit_date),
                time_in            = FormatTime(r.visitor_request_time_in),
                time_out           = FormatTime(r.visitor_request_time_out),
                num_people         = r.visitor_request_num_people,
                enters_production  = r.visitor_request_enters_production,
                production_reason  = r.visitor_request_production_reason,
                purpose            = r.visitor_request_purpose,
                purpose_detail     = r.visitor_request_purpose_detail,
                approver_email     = r.visitor_request_approver_email,
                status             = r.visitor_request_status,
                can_modify         = CanModify(r),
                approved_by        = r.visitor_request_approved_by,
                reject_reason      = r.visitor_request_reject_reason,
                has_material_takeout = r.visitor_request_has_material_takeout,
                arrival_status     = r.visitor_request_arrival_status,
                arrival_note       = r.visitor_request_arrival_note,
                material_gate_status = r.visitor_request_material_gate_status,
                material_gate_note = r.visitor_request_material_gate_note,
                safety_related     = r.visitor_request_safety_related,
                safety_actions_note = r.visitor_request_safety_actions_note,
                safety_closed      = r.visitor_request_safety_closed,
                close_outcome      = r.visitor_request_close_outcome,
                closed_by          = r.visitor_request_closed_by,
                material_returned_closed = r.visitor_request_material_returned_closed,
                job_status         = r.visitor_request_job_status,
                ga_comment         = r.visitor_request_ga_comment,
                timing_type        = r.visitor_request_timing_type,
                backdated          = r.visitor_request_visit_date < DateOnly.FromDateTime(r.created_date),
                approved_datetime  = r.visitor_request_approved_datetime.HasValue
                    ? r.visitor_request_approved_datetime.Value.ToString("dd-MMM-yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) : null,
                is_notified_line   = r.visitor_request_is_notified_line,
                closed_datetime    = r.visitor_request_closed_datetime.HasValue
                    ? r.visitor_request_closed_datetime.Value.ToString("dd-MMM-yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) : null,
                safety_closed_by   = r.visitor_request_safety_closed_by,
                safety_closed_time = r.visitor_request_safety_closed_time.HasValue
                    ? r.visitor_request_safety_closed_time.Value.ToString("dd-MMM-yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) : null,
                created_by         = r.created_by,
                created_date       = r.created_date.ToString("dd-MMM-yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                modified_by        = r.modified_by,
                modified_date      = r.modified_date.HasValue
                    ? r.modified_date.Value.ToString("dd-MMM-yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) : null,
                visitors = _s1context.TrnVisitorList.AsNoTracking()
                    .Where(v => v.visitor_request_id == id)
                    .OrderBy(v => v.visitor_list_id)
                    .Select(v => new VisitorDetailVisitor { name = v.visitor_name, position = v.visitor_position })
                    .ToList(),
                materials = _s1context.TrnVisitorMaterial.AsNoTracking()
                    .Where(m => m.visitor_request_id == id)
                    .OrderBy(m => m.visitor_material_id)
                    .Select(m => new VisitorDetailMaterial
                    {
                        material_id = m.visitor_material_id,
                        name      = m.visitor_material_name,
                        category  = m.visitor_material_category,
                        model     = m.visitor_material_model,
                        qty       = m.visitor_material_qty,
                        direction = m.visitor_material_direction,
                        image     = m.visitor_material_image,
                        expected_return_date = m.visitor_material_expected_return_date.HasValue
                            ? FormatDate(m.visitor_material_expected_return_date.Value) : null,
                        is_returned = m.visitor_material_is_returned,
                        out_status = m.visitor_material_out_status,
                        out_note   = m.visitor_material_out_note,
                        checked_out_datetime = m.visitor_material_checked_out_datetime.HasValue
                            ? m.visitor_material_checked_out_datetime.Value.ToString("dd-MMM-yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                            : null
                    })
                    .ToList(),
                she = _s1context.TrnVisitorSHE.AsNoTracking()
                    .Where(s => s.visitor_request_id == id)
                    .Select(s => new VisitorSheData
                    {
                        is_related            = s.visitor_she_is_related,
                        is_used_to_work       = s.visitor_she_is_used_to_work,
                        work_type             = s.visitor_she_work_type,
                        work_type_other       = s.visitor_she_work_type_other,
                        chk_equipment_brought = s.visitor_she_chk_equipment_brought,
                        chk_cert_height       = s.visitor_she_chk_cert_height,
                        chk_health_check      = s.visitor_she_chk_health_check,
                        chk_cert_crane        = s.visitor_she_chk_cert_crane
                    })
                    .FirstOrDefault()
            };
        }
    }
}

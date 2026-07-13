using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.VisitorRequest
{
    public class TrnVisitorRequestModel : BaseModel
    {
        [Key]
        public int visitor_request_id { get; set; }

        // requester (auto from login)
        public string visitor_request_name { get; set; } = string.Empty;
        public string visitor_request_email { get; set; } = string.Empty;
        public string visitor_request_dept_code { get; set; } = string.Empty;

        // core request
        public string visitor_request_responsible_person { get; set; } = string.Empty;
        public string visitor_request_company { get; set; } = string.Empty;
        public DateOnly visitor_request_visit_date { get; set; }
        public TimeSpan visitor_request_time_in { get; set; }
        public TimeSpan visitor_request_time_out { get; set; }
        public int visitor_request_num_people { get; set; }
        public bool visitor_request_enters_production { get; set; }
        public string? visitor_request_production_reason { get; set; }
        public string visitor_request_purpose { get; set; } = string.Empty;   // short text shown in the LINE notification (max 80)
        public string? visitor_request_purpose_detail { get; set; }            // optional longer detail (~3 lines), not sent to LINE
        public string visitor_request_approver_email { get; set; } = string.Empty;

        // approval
        public string visitor_request_status { get; set; } = "pending";
        public string? visitor_request_approved_by { get; set; }
        public DateTime? visitor_request_approved_datetime { get; set; }
        public string? visitor_request_reject_reason { get; set; }

        // timing / line
        public string? visitor_request_timing_type { get; set; }
        public bool visitor_request_is_notified_line { get; set; }

        // arrival / job closure
        public string? visitor_request_arrival_status { get; set; }
        public string? visitor_request_arrival_note { get; set; }
        public string? visitor_request_close_outcome { get; set; }
        public bool visitor_request_job_status { get; set; }
        public string? visitor_request_closed_by { get; set; }
        public DateTime? visitor_request_closed_datetime { get; set; }

        // safety (SHE)
        public bool visitor_request_safety_related { get; set; }
        public string? visitor_request_safety_actions_note { get; set; }
        public bool visitor_request_safety_closed { get; set; }
        public string? visitor_request_safety_closed_by { get; set; }
        public DateTime? visitor_request_safety_closed_time { get; set; }

        // material take-out
        public bool visitor_request_has_material_takeout { get; set; }
        public string? visitor_request_material_gate_status { get; set; }
        public string? visitor_request_material_gate_note { get; set; }
        public bool visitor_request_material_returned_closed { get; set; }

        // misc
        public string? visitor_request_ga_comment { get; set; }
    }
}

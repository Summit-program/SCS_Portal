using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Models.VisitorRequest;

namespace SCS_Portal.Services.VisitorRequest
{
    public class EditVisitorItem
    {
        public string name { get; set; } = "";
        public string? position { get; set; }
    }

    public class EditMaterialItem
    {
        public string? category { get; set; }
        public string name { get; set; } = "";
        public string? model { get; set; }
        public int qty { get; set; }
        public string direction { get; set; } = "out";
        public string? image { get; set; }
        public string? expected_return_date { get; set; }   // ISO yyyy-MM-dd for the date input
    }

    // Raw editable snapshot used to pre-fill the create form in edit mode.
    public class VisitorRequestEditData
    {
        public int visitor_request_id { get; set; }
        public string requester_name { get; set; } = "";
        public string dept_code { get; set; } = "";
        public string responsible_person { get; set; } = "";
        public string company { get; set; } = "";
        public string visit_date { get; set; } = "";   // ISO yyyy-MM-dd (locked)
        public string time_in { get; set; } = "";       // HH:mm (locked)
        public string time_out { get; set; } = "";      // HH:mm (locked)
        public int num_people { get; set; }
        public bool enters_production { get; set; }
        public string purpose { get; set; } = "";
        public string? purpose_detail { get; set; }
        public string approver_email { get; set; } = "";
        public string status { get; set; } = "";
        public bool can_modify { get; set; }
        public List<EditVisitorItem> visitors { get; set; } = new();
        public List<EditMaterialItem> materials { get; set; } = new();
    }

    public partial class VisitorRequestService
    {
        // Edit/cancel are allowed only on an active request whose visit window has not yet ended.
        internal static bool CanModify(TrnVisitorRequestModel e)
        {
            if (e.visitor_request_status != "pending" && e.visitor_request_status != "approved") return false;
            var end = e.visitor_request_visit_date.ToDateTime(TimeOnly.FromTimeSpan(e.visitor_request_time_out));
            return DateTimeHelper.NowUnspecified <= end;
        }

        public VisitorRequestEditData? GetEditData(int id)
        {
            var r = _s1context.TrnVisitorRequest.AsNoTracking()
                .FirstOrDefault(x => x.visitor_request_id == id);
            if (r == null) return null;

            return new VisitorRequestEditData
            {
                visitor_request_id = r.visitor_request_id,
                requester_name     = r.visitor_request_name,
                dept_code          = r.visitor_request_dept_code,
                responsible_person = r.visitor_request_responsible_person,
                company            = r.visitor_request_company,
                visit_date         = r.visitor_request_visit_date.ToString("yyyy-MM-dd"),
                time_in            = r.visitor_request_time_in.ToString(@"hh\:mm"),
                time_out           = r.visitor_request_time_out.ToString(@"hh\:mm"),
                num_people         = r.visitor_request_num_people,
                enters_production  = r.visitor_request_enters_production,
                purpose            = r.visitor_request_purpose,
                purpose_detail     = r.visitor_request_purpose_detail,
                approver_email     = r.visitor_request_approver_email,
                status             = r.visitor_request_status,
                can_modify         = CanModify(r),
                visitors = _s1context.TrnVisitorList.AsNoTracking()
                    .Where(v => v.visitor_request_id == id)
                    .OrderBy(v => v.visitor_list_id)
                    .Select(v => new EditVisitorItem { name = v.visitor_name, position = v.visitor_position })
                    .ToList(),
                materials = _s1context.TrnVisitorMaterial.AsNoTracking()
                    .Where(m => m.visitor_request_id == id)
                    .OrderBy(m => m.visitor_material_id)
                    .Select(m => new EditMaterialItem
                    {
                        category  = m.visitor_material_category,
                        name      = m.visitor_material_name,
                        model     = m.visitor_material_model,
                        qty       = m.visitor_material_qty,
                        direction = m.visitor_material_direction,
                        image     = m.visitor_material_image,
                        expected_return_date = m.visitor_material_expected_return_date.HasValue
                            ? m.visitor_material_expected_return_date.Value.ToString("yyyy-MM-dd") : null
                    })
                    .ToList()
            };
        }
    }
}

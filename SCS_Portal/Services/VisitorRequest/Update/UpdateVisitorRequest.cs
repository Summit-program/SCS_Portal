using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Helpers;
using SCS_Portal.Models.VisitorRequest;

namespace SCS_Portal.Services.VisitorRequest
{
    // Same shape as create, plus the id of the record being edited.
    public class VisitorRequestEditRequest : VisitorRequestCreateRequest
    {
        public int visitor_request_id { get; set; }
    }

    public partial class VisitorRequestService
    {
        // Full edit of an existing request. Visit date and times are never changed here.
        public async Task<(bool success, string message)> UpdateAsync(VisitorRequestEditRequest req, IFormFileCollection files, string employeeCode)
        {
            // ---- validation (everything except date/time, which are locked) ----
            if (string.IsNullOrWhiteSpace(req.requester_name))     return (false, "Requester is required.");
            if (string.IsNullOrWhiteSpace(req.dept_code))          return (false, "Department is required.");
            if (string.IsNullOrWhiteSpace(req.responsible_person)) return (false, "Responsible person is required.");
            if (string.IsNullOrWhiteSpace(req.company))            return (false, "Company is required.");
            if (req.num_people < 1)                                return (false, "Number of visitors must be at least 1.");
            if (string.IsNullOrWhiteSpace(req.purpose))            return (false, "Purpose is required.");
            if (req.purpose!.Trim().Length > 80)                  return (false, "Purpose for Line Notification must not exceed 80 characters.");
            if (string.IsNullOrWhiteSpace(req.approver_email))     return (false, "Approver is required.");

            var visitors = (req.visitors ?? new())
                .Where(v => !string.IsNullOrWhiteSpace(v.name))
                .ToList();
            if (visitors.Count == 0) return (false, "At least one visitor is required.");
            if (req.num_people != visitors.Count)
                return (false, $"Number of people ({req.num_people}) must match the visitor list ({visitors.Count}).");

            // ---- material validation ----
            var materials = new List<MaterialItemRequest>();
            if (req.has_material_takeout)
            {
                materials = (req.materials ?? new())
                    .Where(m => !string.IsNullOrWhiteSpace(m.item_name))
                    .ToList();
                if (materials.Count == 0)
                    return (false, "Add at least one material item, or turn off material take-out.");

                foreach (var m in materials)
                {
                    var dir = (m.direction ?? "out").Trim().ToLowerInvariant();
                    if (dir != "in" && dir != "out") return (false, "Material direction must be 'in' or 'out'.");
                    if (m.qty < 1) return (false, "Material quantity must be at least 1.");
                }
            }

            try
            {
                var entry = await _s1context.TrnVisitorRequest.FindAsync(req.visitor_request_id);
                if (entry == null) return (false, "Request not found.");
                if (entry.visitor_request_status != "pending" && entry.visitor_request_status != "approved")
                    return (false, $"A {entry.visitor_request_status} request can no longer be edited.");
                if (!CanModify(entry))
                    return (false, "The visit period has passed; this request can no longer be edited.");

                // Full edit — the visit date/time can always change (edit is admin/approver-driven for
                // approved, and the requester's own pending requests). Only pending & approved reach here.
                if (req.visit_date_start == null)
                    return (false, "Visit date is required.");
                if (string.IsNullOrWhiteSpace(req.time_in) || string.IsNullOrWhiteSpace(req.time_out))
                    return (false, "Time in and time out are required.");
                if (!TimeSpan.TryParse(req.time_in, out var newTimeIn))   return (false, "Invalid time in.");
                if (!TimeSpan.TryParse(req.time_out, out var newTimeOut)) return (false, "Invalid time out.");
                if (newTimeOut <= newTimeIn) return (false, "Time out must be after time in.");
                var newVisitDate = DateOnly.FromDateTime(req.visit_date_start.Value.Date);

                var name = await _employeeLookup.GetEmployeeNameAsync(employeeCode);
                var now = DateTimeHelper.NowUnspecified;

                // Resolve each material image up-front: new upload wins, else keep the existing one.
                var materialImages = new List<string?>();
                foreach (var m in materials)
                {
                    var saved = await SaveMaterialPhotoAsync(files, m.photo_index);
                    materialImages.Add(saved ?? (string.IsNullOrWhiteSpace(m.existing_image) ? null : m.existing_image));
                }

                await using var tx = await _s1context.Database.BeginTransactionAsync();

                // Visit date/time are editable on every edit (validated above).
                entry.visitor_request_visit_date = newVisitDate;
                entry.visitor_request_time_in    = newTimeIn;
                entry.visitor_request_time_out   = newTimeOut;
                entry.visitor_request_name               = req.requester_name!.Trim();
                entry.visitor_request_dept_code          = req.dept_code!.Trim();
                entry.visitor_request_responsible_person = req.responsible_person!.Trim();
                entry.visitor_request_company            = req.company!.Trim();
                entry.visitor_request_num_people         = req.num_people;
                entry.visitor_request_enters_production  = req.enters_production;
                entry.visitor_request_production_reason  = null;
                entry.visitor_request_purpose            = req.purpose!.Trim();
                entry.visitor_request_purpose_detail     = string.IsNullOrWhiteSpace(req.purpose_detail) ? null : req.purpose_detail!.Trim();
                entry.visitor_request_approver_email     = req.approver_email!.Trim();
                entry.visitor_request_has_material_takeout = req.has_material_takeout && materials.Count > 0;
                entry.modified_by   = name;
                entry.modified_date = now;

                // Replace child rows (visitors + materials).
                _s1context.TrnVisitorList.RemoveRange(
                    _s1context.TrnVisitorList.Where(v => v.visitor_request_id == entry.visitor_request_id));
                _s1context.TrnVisitorMaterial.RemoveRange(
                    _s1context.TrnVisitorMaterial.Where(m => m.visitor_request_id == entry.visitor_request_id));
                await _s1context.SaveChangesAsync();

                _s1context.TrnVisitorList.AddRange(visitors.Select(v => new TrnVisitorListModel
                {
                    visitor_request_id = entry.visitor_request_id,
                    visitor_name       = v.name!.Trim(),
                    visitor_position   = string.IsNullOrWhiteSpace(v.position) ? null : v.position!.Trim(),
                    created_by   = name,
                    created_date = now
                }));

                for (int i = 0; i < materials.Count; i++)
                {
                    var m = materials[i];
                    _s1context.TrnVisitorMaterial.Add(new TrnVisitorMaterialModel
                    {
                        visitor_request_id                  = entry.visitor_request_id,
                        visitor_material_name               = m.item_name!.Trim(),
                        visitor_material_category           = string.IsNullOrWhiteSpace(m.category) ? null : m.category!.Trim(),
                        visitor_material_model              = string.IsNullOrWhiteSpace(m.model) ? null : m.model!.Trim(),
                        visitor_material_qty                = m.qty,
                        visitor_material_image              = materialImages[i],
                        visitor_material_direction          = (m.direction ?? "out").Trim().ToLowerInvariant(),
                        visitor_material_expected_return_date = m.expected_return_date?.Date,
                        created_by   = name,
                        created_date = now
                    });
                }

                await _s1context.SaveChangesAsync();
                await tx.CommitAsync();
                return (true, "Request updated successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}

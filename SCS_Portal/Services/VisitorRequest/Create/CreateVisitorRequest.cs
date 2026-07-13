using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Helpers;
using SCS_Portal.Models.VisitorRequest;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Formats.Webp;

namespace SCS_Portal.Services.VisitorRequest
{
    public class VisitorItemRequest
    {
        public string? name { get; set; }
        public string? position { get; set; }
    }

    public class MaterialItemRequest
    {
        public string? category { get; set; }
        public string? item_name { get; set; }
        public string? model { get; set; }
        public int qty { get; set; } = 1;
        public string? direction { get; set; }                  // 'in' / 'out'
        public DateTime? expected_return_date { get; set; }
        public int photo_index { get; set; } = -1;              // -1 = no photo; else matches form file "photo_{index}"
        public string? existing_image { get; set; }             // edit mode: keep this stored image when no new photo is uploaded
    }

    public class VisitorRequestCreateRequest
    {
        public string? requester_name { get; set; }
        public string? dept_code { get; set; }
        public string? responsible_person { get; set; }
        public string? company { get; set; }
        public DateTime? visit_date_start { get; set; }
        public DateTime? visit_date_end { get; set; }
        public string? time_in { get; set; }
        public string? time_out { get; set; }
        public int num_people { get; set; }
        public bool enters_production { get; set; }
        public string? purpose { get; set; }
        public string? purpose_detail { get; set; }
        public string? approver_email { get; set; }
        public List<VisitorItemRequest> visitors { get; set; } = new();
        public bool has_material_takeout { get; set; }
        public List<MaterialItemRequest> materials { get; set; } = new();
    }

    public partial class VisitorRequestService
    {
        public async Task<(bool success, string message)> CreateAsync(VisitorRequestCreateRequest req, IFormFileCollection files, string employeeCode)
        {
            // ---- validation (spec §6.1) ----
            if (string.IsNullOrWhiteSpace(req.requester_name))       return (false, "Requester is required.");
            if (string.IsNullOrWhiteSpace(req.dept_code))            return (false, "Department is required.");
            if (string.IsNullOrWhiteSpace(req.responsible_person))   return (false, "Responsible person is required.");
            if (string.IsNullOrWhiteSpace(req.company))              return (false, "Company is required.");
            if (req.visit_date_start == null)                        return (false, "Visit date is required.");
            if (string.IsNullOrWhiteSpace(req.time_in) || string.IsNullOrWhiteSpace(req.time_out))
                return (false, "Time in and time out are required.");
            if (req.num_people < 1)                                  return (false, "Number of visitors must be at least 1.");
            if (string.IsNullOrWhiteSpace(req.purpose))              return (false, "Purpose is required.");
            if (req.purpose!.Trim().Length > 80)                     return (false, "Purpose for Line Notification must not exceed 80 characters.");
            if (string.IsNullOrWhiteSpace(req.approver_email))       return (false, "Approver is required.");

            var visitors = (req.visitors ?? new())
                .Where(v => !string.IsNullOrWhiteSpace(v.name))
                .ToList();
            if (visitors.Count == 0) return (false, "At least one visitor is required.");
            if (req.num_people != visitors.Count)
                return (false, $"Number of people ({req.num_people}) must match the visitor list ({visitors.Count}).");

            if (!TimeSpan.TryParse(req.time_in, out var timeIn))   return (false, "Invalid time in.");
            if (!TimeSpan.TryParse(req.time_out, out var timeOut)) return (false, "Invalid time out.");
            if (timeOut <= timeIn) return (false, "Time out must be after time in.");

            var dateStart = req.visit_date_start.Value.Date;
            var dateEnd = (req.visit_date_end?.Date ?? dateStart);
            if (dateEnd < dateStart) return (false, "Visit end date cannot be before the start date.");
            if ((dateEnd - dateStart).Days > 4) return (false, "Visit range cannot exceed 5 days.");

            // ---- material validation (up-front, before any file is written) ----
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
                // logged-in user — used only for audit (created_by), not as the requester
                var currentUserName = _tigercontext.PNT_Person.AsNoTracking()
                    .Where(p => p.PersonCode == employeeCode && p.ResignStatus == true && p.ChkDeletePerson == true)
                    .Select(p => p.FnameE + " " + p.LnameE)
                    .FirstOrDefault();
                if (currentUserName == null) return (false, "User not found or inactive.");

                var now = DateTimeHelper.NowUnspecified;

                // Save each material photo once; the per-day copies share the same stored image.
                var materialImages = new List<string?>();
                foreach (var m in materials)
                    materialImages.Add(await SaveMaterialPhotoAsync(files, m.photo_index));

                // V.1 is single-day (spec decision 8): a picked range expands to one identical record per day.
                var days = new List<DateOnly>();
                for (var d = dateStart; d <= dateEnd; d = d.AddDays(1))
                    days.Add(DateOnly.FromDateTime(d));

                await using var tx = await _s1context.Database.BeginTransactionAsync();

                foreach (var day in days)
                {
                    var request = new TrnVisitorRequestModel
                    {
                        visitor_request_name               = req.requester_name!.Trim(),
                        visitor_request_email              = string.Empty,
                        visitor_request_dept_code          = req.dept_code!.Trim(),
                        visitor_request_responsible_person = req.responsible_person!.Trim(),
                        visitor_request_company            = req.company!.Trim(),
                        visitor_request_visit_date         = day,
                        visitor_request_time_in            = timeIn,
                        visitor_request_time_out           = timeOut,
                        visitor_request_num_people         = req.num_people,
                        visitor_request_enters_production  = req.enters_production,
                        visitor_request_production_reason  = null,
                        visitor_request_purpose            = req.purpose!.Trim(),
                        visitor_request_purpose_detail     = string.IsNullOrWhiteSpace(req.purpose_detail) ? null : req.purpose_detail!.Trim(),
                        visitor_request_approver_email     = req.approver_email!.Trim(),
                        visitor_request_status             = "pending",
                        visitor_request_has_material_takeout = req.has_material_takeout && materials.Count > 0,
                        created_by   = currentUserName,
                        created_date = now
                    };

                    _s1context.TrnVisitorRequest.Add(request);
                    await _s1context.SaveChangesAsync();

                    _s1context.TrnVisitorList.AddRange(visitors.Select(v => new TrnVisitorListModel
                    {
                        visitor_request_id = request.visitor_request_id,
                        visitor_name       = v.name!.Trim(),
                        visitor_position   = string.IsNullOrWhiteSpace(v.position) ? null : v.position!.Trim(),
                        created_by   = currentUserName,
                        created_date = now
                    }));

                    if (materials.Count > 0)
                    {
                        for (int i = 0; i < materials.Count; i++)
                        {
                            var m = materials[i];
                            _s1context.TrnVisitorMaterial.Add(new TrnVisitorMaterialModel
                            {
                                visitor_request_id                  = request.visitor_request_id,
                                visitor_material_name               = m.item_name!.Trim(),
                                visitor_material_category           = string.IsNullOrWhiteSpace(m.category) ? null : m.category!.Trim(),
                                visitor_material_model              = string.IsNullOrWhiteSpace(m.model) ? null : m.model!.Trim(),
                                visitor_material_qty                = m.qty,
                                visitor_material_image              = materialImages[i],
                                visitor_material_direction          = (m.direction ?? "out").Trim().ToLowerInvariant(),
                                visitor_material_expected_return_date = m.expected_return_date?.Date,
                                created_by   = currentUserName,
                                created_date = now
                            });
                        }
                    }
                    await _s1context.SaveChangesAsync();
                }

                await tx.CommitAsync();
                return (true, days.Count == 1
                    ? "Request submitted successfully."
                    : $"Created {days.Count} daily requests ({FormatDate(dateStart)} – {FormatDate(dateEnd)}).");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        private static async Task<string?> SaveMaterialPhotoAsync(IFormFileCollection? files, int photoIndex)
        {
            if (files == null || photoIndex < 0) return null;
            var file = files.GetFile($"photo_{photoIndex}");
            if (file == null || file.Length == 0) return null;

            var uploadPath = Path.Combine(@"D:\S1_Images", "VisitorMaterials");
            if (!Directory.Exists(uploadPath)) Directory.CreateDirectory(uploadPath);

            var fileName = Guid.NewGuid().ToString() + ".webp";
            var filePath = Path.Combine(uploadPath, fileName);

            // resize (max 1280px) + re-encode to WebP to save server space — same as ScrapRecorder
            using var image = await Image.LoadAsync(file.OpenReadStream());

            if (image.Width > 1280 || image.Height > 1280)
                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Size = new Size(1280, 1280),
                    Mode = ResizeMode.Max
                }));

            image.Mutate(x => x.AutoOrient());

            await image.SaveAsWebpAsync(filePath, new WebpEncoder { Quality = 75 });

            return $"Images/VisitorMaterials/{fileName}";
        }
    }
}

using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.DummyTracking
{
    public class DummyTrackingDetailResponse
    {
        public int dummy_tracking_id { get; set; }
        public int map_work_center_id { get; set; }
        public string machine { get; set; } = string.Empty;
        public string dept { get; set; } = string.Empty;
        public string tracking_date { get; set; } = string.Empty;
        public string? part { get; set; }
        public string? lot { get; set; }
        public int? qty { get; set; }
        public string adjuster_id { get; set; } = string.Empty;
        public string adjuster_name { get; set; } = string.Empty;
        public string operator_id { get; set; } = string.Empty;
        public string operator_name { get; set; } = string.Empty;
        public bool result { get; set; }
        public string status { get; set; } = string.Empty;
        public string? approved_by { get; set; }
        public string? approved_by_name { get; set; }
        public string? approved_on { get; set; }
        public string? image1 { get; set; }
        public string? image2 { get; set; }
        public string? image3 { get; set; }
        public string? image4 { get; set; }
        public string? image5 { get; set; }
        public string? image6 { get; set; }
        public string? remark { get; set; }
        public List<int> reason_cam_ids { get; set; } = new();
    }

    public partial class DummyTrackingService
    {
        public async Task<DummyTrackingDetailResponse?> GetByIdAsync(int id)
        {
            var record = await _s1context.TrnDummyTracking
                .AsNoTracking()
                .Where(t => t.dummy_tracking_id == id)
                .FirstOrDefaultAsync();

            if (record == null) return null;

            var workCenter = await _s1context.MasMapWorkCenter
                .AsNoTracking()
                .Where(m => m.map_work_center_id == record.map_work_center_id)
                .Select(m => new { m.map_work_center_machine, m.map_work_center_dept })
                .FirstOrDefaultAsync();

            var personCodes = new[] { record.dummy_tracking_adjuster_id, record.dummy_tracking_operator_id, record.dummy_tracking_approved_by }
                .Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();

            // Tiger HR can hold duplicate/ghost rows per PersonCode; de-dup preferring the active
            // row so ToDictionary can't throw on a duplicate key.
            var nameMap = (await _tigercontext.PNT_Person
                .Where(p => p.PersonCode != null && personCodes.Contains(p.PersonCode))
                .Select(p => new { PersonCode = p.PersonCode!, Name = (p.FnameE + " " + p.LnameE).Trim(), p.ResignStatus, p.ChkDeletePerson })
                .ToListAsync())
                .GroupBy(p => p.PersonCode)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.ChkDeletePerson)
                          .ThenByDescending(x => x.ResignStatus)
                          .First().Name);

            string ResolveName(string? code) =>
                !string.IsNullOrEmpty(code) && nameMap.TryGetValue(code, out var n) ? n : (code ?? "");

            var reasonIds = await _s1context.TrnDummyReason
                .AsNoTracking()
                .Where(r => r.dummy_tracking_id == id)
                .Select(r => r.reason_cam_id)
                .ToListAsync();

            return new DummyTrackingDetailResponse
            {
                dummy_tracking_id = record.dummy_tracking_id,
                map_work_center_id = record.map_work_center_id,
                machine = workCenter?.map_work_center_machine ?? "",
                dept = workCenter?.map_work_center_dept.ToString() ?? "",
                tracking_date = record.dummy_tracking_date.ToString("yyyy-MM-ddTHH:mm"),
                part = record.dummy_tracking_part,
                lot = record.dummy_tracking_lot,
                qty = record.dummy_tracking_qty,
                adjuster_id = record.dummy_tracking_adjuster_id,
                adjuster_name = ResolveName(record.dummy_tracking_adjuster_id),
                operator_id = record.dummy_tracking_operator_id,
                operator_name = ResolveName(record.dummy_tracking_operator_id),
                result = record.dummy_tracking_result,
                status = record.dummy_tracking_status,
                approved_by = record.dummy_tracking_approved_by,
                approved_by_name = record.dummy_tracking_approved_by != null ? ResolveName(record.dummy_tracking_approved_by) : null,
                approved_on = record.dummy_tracking_approved_on?.ToString("dd/MM/yyyy HH:mm"),
                image1 = record.dummy_tracking_image1,
                image2 = record.dummy_tracking_image2,
                image3 = record.dummy_tracking_image3,
                image4 = record.dummy_tracking_image4,
                image5 = record.dummy_tracking_image5,
                image6 = record.dummy_tracking_image6,
                remark = record.dummy_tracking_remark,
                reason_cam_ids = reasonIds
            };
        }
    }
}

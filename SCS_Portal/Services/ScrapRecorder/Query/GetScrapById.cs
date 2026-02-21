namespace SCS_Portal.Services.ScrapRecorder
{
    public class ScrapDetailResponse
    {
        public int scrap_id { get; set; }
        public DateTime scrap_date { get; set; }
        public string scrap_category { get; set; } = "";
        public int map_work_center_id { get; set; }
        public string scrap_part { get; set; } = "";
        public string scrap_lot { get; set; } = "";
        public string? scrap_woc { get; set; }
        public decimal? scrap_total_weight { get; set; }
        public decimal? scrap_tare_weight { get; set; }
        public decimal? scrap_tray_weight { get; set; }
        public decimal? scrap_weight { get; set; }
        public decimal? scrap_ng_weight { get; set; }
        public decimal? scrap_ng_quantity { get; set; }
        public string scrap_reason { get; set; } = "";
        public string? scrap_container_id { get; set; }
        public string? scrap_remark { get; set; }
        public string? scrap_image_entry { get; set; }
        public string? scrap_emp_id { get; set; }
        public string? scrap_status { get; set; }
        public string? scrap_image_checker { get; set; }
        public string? scrap_emp_id_checker { get; set; }
        public string? dept { get; set; }
        public string? machine { get; set; }
        public string? recorder_name { get; set; }
        public string? checker_name { get; set; }
        public bool? scrap_isdiscard { get; set; }

    }

    public partial class ScrapRecorderService
    {
        public ScrapDetailResponse? GetScrapById(int id)
        {
            var scrap = _s1context.TrnScrap
                .Where(s => s.scrap_id == id)
                .Select(s => new
                {
                    s.scrap_id,
                    s.scrap_date,
                    s.scrap_category,
                    s.map_work_center_id,
                    s.scrap_part,
                    s.scrap_lot,
                    s.scrap_woc,
                    s.scrap_total_weight,
                    s.scrap_tare_weight,
                    s.scrap_tray_weight,
                    s.scrap_weight,
                    s.scrap_ng_weight,
                    s.scrap_ng_quantity,
                    s.scrap_reason,
                    s.scrap_container_id,
                    s.scrap_remark,
                    s.scrap_image_entry,
                    s.scrap_image_checker,
                    s.scrap_emp_id,
                    s.scrap_emp_id_checker,
                    s.scrap_status,
                    s.scrap_isdiscard,
                    dept = _s1context.MasMapWorkCenter
                        .Where(m => m.map_work_center_id == s.map_work_center_id)
                        .Select(m => m.map_work_center_dept)
                        .FirstOrDefault(),
                    machine = _s1context.MasMapWorkCenter
                        .Where(m => m.map_work_center_id == s.map_work_center_id)
                        .Select(m => m.map_work_center_machine)
                        .FirstOrDefault()
                })
                .FirstOrDefault();

            if (scrap == null) return null;

            var recorderName = _tigercontext.PNT_Person
                .Where(p => p.PersonCode == scrap.scrap_emp_id)
                .Select(p => (p.FnameE + " " + p.LnameE).Trim())
                .FirstOrDefault() ?? scrap.scrap_emp_id;

            var checkerName = !string.IsNullOrEmpty(scrap.scrap_emp_id_checker)
                ? _tigercontext.PNT_Person
                    .Where(p => p.PersonCode == scrap.scrap_emp_id_checker)
                    .Select(p => (p.FnameE + " " + p.LnameE).Trim())
                    .FirstOrDefault() ?? scrap.scrap_emp_id_checker
                : null;

            return new ScrapDetailResponse
            {
                scrap_id = scrap.scrap_id,
                scrap_date = scrap.scrap_date,
                scrap_category = scrap.scrap_category.ToString(),
                map_work_center_id = scrap.map_work_center_id,
                scrap_part = scrap.scrap_part,
                scrap_lot = scrap.scrap_lot,
                scrap_woc = scrap.scrap_woc,
                scrap_total_weight = scrap.scrap_total_weight,
                scrap_tare_weight = scrap.scrap_tare_weight,
                scrap_tray_weight = scrap.scrap_tray_weight,
                scrap_weight = scrap.scrap_weight,
                scrap_ng_weight = scrap.scrap_ng_weight,
                scrap_ng_quantity = scrap.scrap_ng_quantity,
                scrap_reason = scrap.scrap_reason,
                scrap_container_id = scrap.scrap_container_id,
                scrap_remark = scrap.scrap_remark,
                scrap_image_entry = scrap.scrap_image_entry,
                scrap_image_checker = scrap.scrap_image_checker,
                scrap_emp_id = scrap.scrap_emp_id,
                scrap_emp_id_checker = scrap.scrap_emp_id_checker,
                scrap_status = scrap.scrap_status.ToString(),
                scrap_isdiscard = scrap.scrap_isdiscard,
                dept = scrap.dept.ToString(),
                machine = scrap.machine,
                recorder_name = recorderName,
                checker_name = checkerName
            };
        }
    }
}

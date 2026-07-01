using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.VisitorRequest
{
    public class TrnVisitorListModel : BaseModel
    {
        [Key]
        public int visitor_list_id { get; set; }
        public int visitor_request_id { get; set; }
        public string visitor_name { get; set; } = string.Empty;
        public string? visitor_position { get; set; }
    }
}

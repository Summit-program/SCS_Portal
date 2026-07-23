using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.TigerEHR
{
    public class TAM_ApproveGroupModel
    {
        [Key]
        public decimal groupid { get; set; }
        public string groupcode { get; set; } = string.Empty;
        public decimal? personid1 { get; set; }
        public decimal? personid2 { get; set; }
        public decimal? personid3 { get; set; }
    }
}

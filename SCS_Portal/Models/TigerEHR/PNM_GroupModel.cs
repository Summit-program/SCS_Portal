using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.TigerEHR
{
    [Table("PNM_Cmb4")]
    public class PNM_GroupModel
    {
        [Key]
        [Column("Cmb4ID")]
        public decimal GroupID { get; set; }
        [Column("Cmb4NameT")]
        public string? GroupCode { get; set; }
    }
}

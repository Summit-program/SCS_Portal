using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace SCS_Portal.Models.TigerEHR
{
    [Table("PNM_Cmb2")]
    public class PNM_DeptModel
    {
        [Key]
        [Column("Cmb2ID")]
        public decimal deptID { get; set; }
        [Column("Cmb2Code")]
        public string? deptCode { get; set; }
        [Column("Cmb2NameT")]
        public string? deptName { get; set; }
        [Column("Cmb2NameE")]
        public string? deptNameE { get; set; }

    }
}

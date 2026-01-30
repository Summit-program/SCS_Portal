using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace SCS_Portal.Models.TigerEHR
{
    [Table("PNM_Cmb3")]
    public class PNM_PositionModel
    {
        [Key]
        [Column("Cmb3ID")]
        public decimal PositionID { get; set; }
        [Column("Cmb3Code")]
        public string? PositionCode { get; set; }
        public string? PositionNameT { get; set; }
        public string? PositionNameE { get; set; }
    }
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace SCS_Portal.Models.TigerEHR
{
    [Table("PNM_Position")]
    public class PNM_PositionModel
    {
        [Key]
        public decimal PositionID { get; set; }
        public string? PositionCode { get; set; }
        public string? PositionNameT { get; set; }
        public string? PositionNameE { get; set; }
    }
}

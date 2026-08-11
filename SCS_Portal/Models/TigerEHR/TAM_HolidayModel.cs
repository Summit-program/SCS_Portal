using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.TigerEHR
{
    [Table("TAM_Holiday")]
    public class TAM_HolidayModel
    {
        [Key]
        public decimal ID_Holiday { get; set; }
        public DateTime? Holiday_Date { get; set; }   // nullable in Tiger (no NULLs today, but the column allows them)
        public string? Holiday_Note { get; set; }
    }
}

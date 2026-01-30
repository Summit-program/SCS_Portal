using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace SCS_Portal.Models.TigerEHR
{
    public class PNT_PersonDetailModel
    {
        [Key]
        public decimal PersonDetailID { get; set; }
        public decimal? PersonID { get; set; }
        public string? Tel { get; set; }
        public string? Email { get; set; }
    }
}

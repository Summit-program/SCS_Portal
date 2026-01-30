using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace SCS_Portal.Models.TigerEHR
{
    public class PNM_InitialModel
    {
        [Key]
        public decimal InitialID { get; set; }
        public string? InitialE { get; set; }
    }
}

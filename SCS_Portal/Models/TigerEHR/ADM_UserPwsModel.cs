using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace SCS_Portal.Models.TigerEHR
{
    public class ADM_UserPwsModel
    {
        [Key]
        public decimal ID_UserPws { get; set; }
        public decimal? PersonID { get; set; }
        public string? Pws { get; set; }
    }
}

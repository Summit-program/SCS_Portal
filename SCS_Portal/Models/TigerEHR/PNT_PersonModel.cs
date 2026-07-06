using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace SCS_Portal.Models.TigerEHR
{
    public class PNT_PersonModel
    {
        [Key]
        public decimal PersonID { get; set; }
        public string? PersonCode { get; set; }
        public decimal? InitialID { get; set; }
        public byte[]? PersonPic { get; set; }
        public string? FnameT { get; set; }
        public string? LnameT { get; set; }
        public string? FnameE { get; set; }
        public string? LnameE { get; set; }
        [Column("Cmb2ID")]
        public decimal deptID { get; set; }
        public DateTime? BirthDate { get; set; }
        public decimal PositionID { get; set; }
        [Column("Cmb4ID")]
        public decimal GroupCode { get; set; }
        public bool ResignStatus { get; set; }
        [Column("chkDeletePerson")]
        public bool ChkDeletePerson { get; set; }
        // Cmb3ID = 4 is Director — excluded from the employee set.
        [Column("Cmb3ID")]
        public decimal Cmb3ID { get; set; }
        public string? IdentityID { get; set; }   // Thai national ID -> Odoo identification_id
        public decimal? SexID { get; set; }        // 1 = Male, 2 = Female -> Odoo gender

    }
}
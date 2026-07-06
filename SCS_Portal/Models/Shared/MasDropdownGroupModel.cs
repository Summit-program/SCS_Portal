using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.Shared
{
    // A dropdown definition per project (e.g. "SHE checkbox"). Cascading dropdowns chain
    // via dropdown_group_parent_id (which group this one depends on).
    public class MasDropdownGroupModel : BaseModel
    {
        [Key]
        public int dropdown_group_id { get; set; }
        public string dropdown_group_project { get; set; } = string.Empty;
        public string dropdown_group_name { get; set; } = string.Empty;
        public int? dropdown_group_parent_id { get; set; }   // NULL = top-level dropdown
        public bool dropdown_group_is_active { get; set; } = true;

        public ICollection<MasDropdownItemModel>? Items { get; set; }
    }
}

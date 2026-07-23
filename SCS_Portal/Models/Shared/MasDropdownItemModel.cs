using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;

namespace SCS_Portal.Models.Shared
{
    // An option inside a dropdown. For cascading, dropdown_item_parent_id points to the
    // parent OPTION this one depends on (NULL = always shown).
    public class MasDropdownItemModel : BaseModel
    {
        [Key]
        public int dropdown_item_id { get; set; }
        public int dropdown_group_id { get; set; }
        public int? dropdown_item_parent_id { get; set; }   // NULL = not dependent on a parent option
        public string dropdown_item_label { get; set; } = string.Empty;
        public string dropdown_item_value { get; set; } = string.Empty;
        public bool dropdown_item_is_active { get; set; } = true;

        public MasDropdownGroupModel? Group { get; set; }
    }
}

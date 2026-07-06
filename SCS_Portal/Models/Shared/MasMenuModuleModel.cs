using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.Shared
{
    public class MasMenuModuleModel : BaseModel
    {
        [Key]
        public int menu_module_id { get; set; }
        public int? menu_parent_module_id { get; set; }   // NULL = top-level (big) module; set = small module nested under that big module
        public string menu_module_label { get; set; } = string.Empty;
        public string menu_module_icon { get; set; } = string.Empty;
        public int menu_module_sort_order { get; set; }
        public bool menu_module_isactive { get; set; } = true;
        public string? menu_module_notification { get; set; }
        public ICollection<MasMenuItemModel> MenuItems { get; set; } = new List<MasMenuItemModel>();
    }
}

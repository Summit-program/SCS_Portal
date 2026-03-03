using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.Shared
{
    public class MasMenuItemModel
    {
        [Key]
        public int menu_item_id { get; set; }
        public int menu_module_id { get; set; }
        public string? menu_item_permission_code { get; set; }
        public string menu_item_label { get; set; } = string.Empty;
        public string menu_item_controller { get; set; } = string.Empty;
        public string menu_item_view { get; set; } = string.Empty;
        public string? menu_item_notification { get; set; }
        public int menu_item_sort_order { get; set; }

        public MasMenuModuleModel? Module { get; set; }
        public MasPermissionModel? Permission { get; set; }
    }
}

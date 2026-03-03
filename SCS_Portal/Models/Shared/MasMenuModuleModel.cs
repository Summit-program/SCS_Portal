using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.Shared
{
    public class MasMenuModuleModel
    {
        [Key]
        public int menu_module_id { get; set; }
        public string menu_module_label { get; set; } = string.Empty;
        public string menu_module_icon { get; set; } = string.Empty;
        public int menu_module_sort_order { get; set; }
        public bool menu_module_isactive { get; set; } = true;
        public string? menu_module_notification { get; set; }
        public string? created_by { get; set; }
        public DateTime created_date { get; set; }
        public string? modified_by { get; set; }
        public DateTime? modified_date { get; set; }

        public ICollection<MasMenuItemModel> MenuItems { get; set; } = new List<MasMenuItemModel>();
    }
}

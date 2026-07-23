using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.Dropdown
{
    public class DropdownGroupNode
    {
        public int id { get; set; }
        public string name { get; set; } = "";
        public int? parent_group_id { get; set; }
        public bool is_leaf { get; set; }   // no child group → render its items as checkboxes
    }

    public class DropdownItemNode
    {
        public int id { get; set; }
        public int group_id { get; set; }
        public int? parent_item_id { get; set; }
        public string label { get; set; } = "";
        public string value { get; set; } = "";
    }

    public class DropdownTree
    {
        public List<DropdownGroupNode> groups { get; set; } = new();
        public List<DropdownItemNode> items { get; set; } = new();
    }

    public partial class DropdownService
    {
        public DropdownTree GetTree(string project)
        {
            var groups = _s1context.MasDropdownGroup.AsNoTracking()
                .Where(g => g.dropdown_group_project == project && g.dropdown_group_is_active)
                .OrderBy(g => g.dropdown_group_id)
                .Select(g => new { g.dropdown_group_id, g.dropdown_group_name, g.dropdown_group_parent_id })
                .ToList();

            var groupIds = groups.Select(g => g.dropdown_group_id).ToList();

            // a group is a leaf (checkbox group) when no other group points to it as a parent
            var parentGroupIds = groups
                .Where(g => g.dropdown_group_parent_id != null)
                .Select(g => g.dropdown_group_parent_id!.Value)
                .ToHashSet();

            var items = _s1context.MasDropdownItem.AsNoTracking()
                .Where(i => groupIds.Contains(i.dropdown_group_id) && i.dropdown_item_is_active)
                .OrderBy(i => i.dropdown_item_id)
                .Select(i => new DropdownItemNode
                {
                    id = i.dropdown_item_id,
                    group_id = i.dropdown_group_id,
                    parent_item_id = i.dropdown_item_parent_id,
                    label = i.dropdown_item_label,
                    value = i.dropdown_item_value
                })
                .ToList();

            return new DropdownTree
            {
                groups = groups.Select(g => new DropdownGroupNode
                {
                    id = g.dropdown_group_id,
                    name = g.dropdown_group_name,
                    parent_group_id = g.dropdown_group_parent_id,
                    is_leaf = !parentGroupIds.Contains(g.dropdown_group_id)
                }).ToList(),
                items = items
            };
        }
    }
}

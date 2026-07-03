namespace SCS_Portal.Models.Shared
{
    public class SidebarModuleVM
    {
        public string Label { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public int NotiCount { get; set; }
        public List<SidebarItemVM> Items { get; set; } = new();     // direct items (a big module keeps 2-level compatibility)
        public List<SidebarModuleVM> SubModules { get; set; } = new(); // small modules nested inside a big module
    }

    public class SidebarItemVM
    {
        public string Label { get; set; } = string.Empty;
        public string Controller { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string? Icon { get; set; }
        public int NotiCount { get; set; }
    }
}

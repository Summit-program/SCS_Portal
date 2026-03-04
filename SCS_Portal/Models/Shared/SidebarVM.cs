namespace SCS_Portal.Models.Shared
{
    public class SidebarModuleVM
    {
        public string Label { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public int NotiCount { get; set; }
        public List<SidebarItemVM> Items { get; set; } = new();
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

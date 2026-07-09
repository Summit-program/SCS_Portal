namespace SCS_Portal.Services.Dropdown
{
    public interface IDropdownService
    {
        // Full active group+item tree for a project, for cascading dropdowns on the client.
        DropdownTree GetTree(string project);
    }
}

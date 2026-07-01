using SCS_Portal.Data;

namespace SCS_Portal.Services.Dropdown
{
    public partial class DropdownService : IDropdownService
    {
        private readonly S1DigitalizeDBContext _s1context;

        public DropdownService(S1DigitalizeDBContext s1context)
        {
            _s1context = s1context;
        }
    }
}

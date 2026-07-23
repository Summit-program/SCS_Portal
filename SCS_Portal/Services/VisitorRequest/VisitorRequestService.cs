using SCS_Portal.Data;
using SCS_Portal.Services.ServiceInterfaces;
using SCS_Portal.Services.VisitorRequest.Digest;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService : IVisitorRequestService
    {
        private readonly S1DigitalizeDBContext _s1context;
        private readonly ApplicationDBContext _tigercontext;
        private readonly IEmployeeLookupService _employeeLookup;
        private readonly IDataTableService _dataTableService;
        private readonly IDigestService _digest;

        // Permission code that identifies who may approve visitor requests.
        private const string ApproverPermCode = "Visitor.approver";

        public VisitorRequestService(S1DigitalizeDBContext s1context, ApplicationDBContext tigercontext, IEmployeeLookupService employeeLookup, IDataTableService dataTableService, IDigestService digest)
        {
            _s1context = s1context;
            _tigercontext = tigercontext;
            _employeeLookup = employeeLookup;
            _dataTableService = dataTableService;
            _digest = digest;
        }
    }
}

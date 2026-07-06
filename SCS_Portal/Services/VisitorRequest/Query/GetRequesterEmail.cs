using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.VisitorRequest
{
    public partial class VisitorRequestService
    {
        // Resolve the requester's email (stored name-only) by matching the active person's English full name.
        // Used for the on-reject notice back to the requester (§7.4c).
        public string? GetRequesterEmail(int id)
        {
            var name = _s1context.TrnVisitorRequest.AsNoTracking()
                .Where(r => r.visitor_request_id == id)
                .Select(r => r.visitor_request_name)
                .FirstOrDefault();
            if (string.IsNullOrWhiteSpace(name)) return null;
            name = name.Trim();

            var personId = _tigercontext.PNT_Person.AsNoTracking()
                .Where(p => p.ResignStatus == true && p.ChkDeletePerson == true
                         && (p.FnameE + " " + p.LnameE) == name)
                .Select(p => (decimal?)p.PersonID)
                .FirstOrDefault();
            if (personId == null) return null;

            return _tigercontext.PNT_PersonDetail.AsNoTracking()
                .Where(d => d.PersonID == personId)
                .Select(d => d.Email)
                .FirstOrDefault();
        }
    }
}

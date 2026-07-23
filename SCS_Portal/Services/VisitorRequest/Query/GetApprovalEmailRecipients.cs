using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.VisitorRequest
{
    public class ApprovalEmailRecipients
    {
        public List<string> To { get; set; } = new();   // requester + approve-group person1 + approver
        public List<string> Cc { get; set; } = new();    // GA / SHE / HR dept emails, minus anyone in To
    }

    public partial class VisitorRequestService
    {
        // Resolve the on-approve email recipients from Tiger HR.
        //   TO  = requester (by name) + person1 of requester's approve group (TAM_ApproveGroup) + approver (stored on request)
        //   CC  = all active employees in GA / SHE / HR departments, deduped against TO
        public ApprovalEmailRecipients GetApprovalEmailRecipients(int id)
        {
            var result = new ApprovalEmailRecipients();

            var req = _s1context.TrnVisitorRequest.AsNoTracking().FirstOrDefault(r => r.visitor_request_id == id);
            if (req == null) return result;

            var active = _tigercontext.PNT_Person.AsNoTracking()
                .Where(p => p.ResignStatus == true && p.ChkDeletePerson == true);
            var details = _tigercontext.PNT_PersonDetail.AsNoTracking();

            var toEmails = new List<string?>();

            // --- requester: stored name-only; match active person by English full name ---
            var requesterName = (req.visitor_request_name ?? "").Trim();
            var requester = active
                .Where(p => (p.FnameE + " " + p.LnameE) == requesterName)
                .Select(p => new { p.PersonID, p.deptID, p.GroupCode })
                .FirstOrDefault();

            if (requester != null)
            {
                toEmails.Add(details.Where(d => d.PersonID == requester.PersonID).Select(d => d.Email).FirstOrDefault());

                // approver = person1 of the requester's approve group
                //   requester's Cmb4 group name (Cmb4NameT) -> TAM_ApproveGroup.groupcode -> personid1
                var groupName = _tigercontext.PNM_Group.AsNoTracking()
                    .Where(g => g.GroupID == requester.GroupCode)
                    .Select(g => g.GroupCode)
                    .FirstOrDefault();

                if (!string.IsNullOrEmpty(groupName))
                {
                    // approvers = person1 + person2 + person3 of the requester's approve group
                    var group = _tigercontext.TAM_ApproveGroup.AsNoTracking()
                        .Where(g => g.groupcode == groupName)
                        .Select(g => new { g.personid1, g.personid2, g.personid3 })
                        .FirstOrDefault();

                    if (group != null)
                    {
                        foreach (var approverPersonId in new[] { group.personid1, group.personid2, group.personid3 })
                        {
                            if (approverPersonId is null or <= 0) continue;   // unset slot
                            var approverEmail = (from d in details
                                                 join p in active on d.PersonID equals (decimal?)p.PersonID
                                                 where d.PersonID == approverPersonId
                                                 select d.Email).FirstOrDefault();
                            toEmails.Add(approverEmail);
                        }
                    }
                }
            }

            // approver (stored on the request)
            toEmails.Add(req.visitor_request_approver_email);

            // --- CC: GA / SHE / HR departments (by Cmb2Code) ---
            var deptIds = _tigercontext.PNM_Dept.AsNoTracking()
                .Where(d => d.deptCode != null &&
                       (d.deptCode.Contains("GA") || d.deptCode.Contains("SE") || d.deptCode.Contains("HR")))
                .Select(d => d.deptID)
                .ToList();

            var ccEmails = (from p in active
                            where deptIds.Contains(p.deptID)
                            join d in details on (decimal?)p.PersonID equals d.PersonID
                            select d.Email).ToList();

            // --- normalize + dedupe (CC drops anything already in TO) ---
            result.To = toEmails
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Select(e => e!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var toLower = result.To.Select(e => e.ToLowerInvariant()).ToHashSet();

            result.Cc = ccEmails
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Select(e => e!.Trim())
                .Where(e => !toLower.Contains(e.ToLowerInvariant()))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return result;
        }
    }
}

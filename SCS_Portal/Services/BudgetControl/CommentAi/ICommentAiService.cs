using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.CommentAi
{
    public interface ICommentAiService
    {
        Task<SummarizeCommentResponse> SummarizeCommentAsync(
            string comment,
            string? commentType,
            CancellationToken cancellationToken = default
        );
    }
}
namespace SCS_Portal.Services.BudgetControl.CommentAi
{
    public partial class CommentAiService : ICommentAiService
    {
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;
        private readonly ILogger<CommentAiService> _logger;

        /// Named HttpClient registered in ServiceExtensions with a 30-second timeout. A named
        /// client rather than a typed one so this service can be Scoped like every other —
        /// AddHttpClient&lt;TClient, TImplementation&gt; would register it as Transient.
        public const string AiHttpClientName = "CommentAi";

        public CommentAiService(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<CommentAiService> logger)
        {
            _httpClient = httpClientFactory.CreateClient(AiHttpClientName);
            _configuration = configuration;
            _logger = logger;
        }

        private static string BuildSummarizePrompt(string comment, string? commentType)
        {
            return $"""
        Comment Type Context: {commentType ?? "General Comment"}

        Task: Summarize the following user comment.

        Strict Rules:
        1. Short & Direct: Make it short, easy to understand, and professional (Thai business language).
        2. Complete Information: Keep all core reasons, facts, and the original meaning intact. Do not lose important context.
        3. No Hallucination: Do not add any new facts, assumptions, explanations, or external information that is not mentioned in the original text.
        4. Clean Output: Output ONLY the final summarized text. No conversational filler, no quotes, and no intro text.

        If comment type is PlanComment:
        - Keep it short and business-like.
        - Focus on budget reason, cause, or explanation.
        - Do not add any new assumptions.
        Original Comment:
        "{comment}"

        Summarized Comment:
        """;
        }
    }
}

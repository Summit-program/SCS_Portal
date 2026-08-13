using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl.CommentAi
{
    public class SummarizeCommentRequest
    {
        public string Comment { get; set; } = string.Empty;
        public string? CommentType { get; set; }
    }

    public class SummarizeCommentResponse
    {
        public bool Success { get; set; }
        public string? Summary { get; set; }
        public string? Message { get; set; }
    }

    public class CommentAiService : ICommentAiService
    {
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;
        private readonly ILogger<CommentAiService> _logger;

        public CommentAiService(HttpClient httpClient, IConfiguration configuration, ILogger<CommentAiService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<SummarizeCommentResponse> SummarizeCommentAsync(
            string comment,
            string? commentType,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(comment))
            {
                return new SummarizeCommentResponse
                {
                    Success = false,
                    Message = "Comment is empty."
                };
            }

            var apiKey =
                Environment.GetEnvironmentVariable("GEMINI_API_KEY")
                ?? _configuration["Gemini:ApiKey"];

            _logger.LogInformation("CommentAiService: API key present = {HasApiKey}", !string.IsNullOrWhiteSpace(apiKey));

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return new SummarizeCommentResponse
                {
                    Success = false,
                    Message = "Gemini API key is not configured."
                };
            }

            var model = _configuration["Gemini:Model"] ?? "gemini-3.5-flash";
            var url = "https://generativelanguage.googleapis.com/v1beta/interactions";

            _logger.LogInformation(
                "CommentAiService: starting request. Url={Url} Model={Model} TokenAlreadyCanceled={AlreadyCanceled}",
                url, model, cancellationToken.IsCancellationRequested);

            var prompt = BuildSummarizePrompt(comment, commentType);

            var payload = new
            {
                model,
                system_instruction = "You are a professional business assistant. Your only task is to summarize user comments into short, concise, and easy-to-read Thai business language. You must strictly preserve the original meaning and core context. Never add any external information, assumptions, or new facts.",
                input = prompt,
                generation_config = new

                {
                    temperature = 0.2
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("x-goog-api-key", apiKey);
            request.Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json"
            );

            var stopwatch = Stopwatch.StartNew();

            try
            {
                using var response = await _httpClient.SendAsync(request, cancellationToken);
                stopwatch.Stop();
                _logger.LogInformation(
                    "CommentAiService: SendAsync completed in {ElapsedMs}ms with status {statusCode}",
                    stopwatch.ElapsedMilliseconds, (int)response.StatusCode);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "CommentAiService: Gemini returned non-success status {StatusCode}. Body={Body}",
                        (int)response.StatusCode, body);
                    return new SummarizeCommentResponse
                    {
                        Success = false,
                        Message = $"Gemini API error: {(int)response.StatusCode}"
                    };
                }

                using var doc = JsonDocument.Parse(body);

                string? summary = null;

                if (doc.RootElement.TryGetProperty("steps", out var steps) &&
                    steps.ValueKind == JsonValueKind.Array &&
                    steps.GetArrayLength() > 0)
                {
                    var lastStep = steps[steps.GetArrayLength() - 1];

                    if (lastStep.TryGetProperty("content", out var content) &&
                        content.ValueKind == JsonValueKind.Array &&
                        content.GetArrayLength() > 0)
                    {
                        var firstContent = content[0];

                        if (firstContent.TryGetProperty("text", out var textElement))
                        {
                            summary = textElement.GetString();
                        }
                    }
                }
                if (string.IsNullOrWhiteSpace(summary))
                {
                    return new SummarizeCommentResponse
                    {
                        Success = false,
                        Message = "Gemini returned an empty summary."
                    };
                }

                return new SummarizeCommentResponse

                {
                    Success = true,
                    Summary = summary.Trim()
                };
            }
            catch (OperationCanceledException ex)
            {
                _logger.LogWarning(ex,
                    "CommentAiService: request canceled/timed out after {ElapsedMs}ms. TokenCanceled={TokenCanceled} ExceptionType={ExceptionType} Message={ExceptionMessage} InnerExceptionType={InnerExceptionType} InnerExceptionMessage={InnerExceptionMessage}",
                    stopwatch.ElapsedMilliseconds, cancellationToken.IsCancellationRequested, ex.GetType().Name, ex.Message, ex.InnerException?.GetType().Name, ex.InnerException?.Message);
                return new SummarizeCommentResponse
                {
                    Success = false,
                    Message = "AI summary request was canceled or timed out."
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex,
                    "CommentAiService: HTTP request failed after {ElapsedMs}ms. ExceptionType={ExceptionType} Message={ExceptionMessage}",
                    stopwatch.ElapsedMilliseconds, ex.GetType().Name, ex.Message);
                return new SummarizeCommentResponse
                {
                    Success = false,
                    Message = $"Unable to connect to Gemini API: {ex.Message}"
                };
            }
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

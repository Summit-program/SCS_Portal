using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SCS_Portal.Models.BudgetControl;

namespace SCS_Portal.Services.BudgetControl
{
    public class CommentAiService : ICommentAiService
    {
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;

        public CommentAiService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _configuration = configuration;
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

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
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

        Original Comment:
        "{comment}"

        Summarized Comment:
        """;
        }
    }
}
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace SCS_Portal.Services.VisitorRequest.Digest
{
    public interface ILineService
    {
        Task<(bool success, string message)> PushAsync(string? groupId, string text);
    }

    public class LineService : ILineService
    {
        private readonly IHttpClientFactory _httpFactory;
        private readonly IOptionsMonitor<VisitorDigestOptions> _options;
        private readonly ILogger<LineService> _logger;

        public LineService(IHttpClientFactory httpFactory, IOptionsMonitor<VisitorDigestOptions> options, ILogger<LineService> logger)
        {
            _httpFactory = httpFactory;
            _options = options;
            _logger = logger;
        }

        public async Task<(bool success, string message)> PushAsync(string? groupId, string text)
        {
            var token = _options.CurrentValue.Line.ChannelAccessToken;

            // Dry-run when not yet configured — log the message so the flow is testable before LINE creds exist.
            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(groupId))
            {
                _logger.LogInformation("[LINE dry-run] to={GroupId}\n{Text}", groupId, text);
                return (true, "dry-run (no token/groupId configured)");
            }

            try
            {
                var client = _httpFactory.CreateClient("Line");
                using var req = new HttpRequestMessage(HttpMethod.Post, "/v2/bot/message/push");
                req.Headers.Add("Authorization", $"Bearer {token}");
                var payload = JsonSerializer.Serialize(new
                {
                    to = groupId,
                    messages = new[] { new { type = "text", text } }
                });
                req.Content = new StringContent(payload, Encoding.UTF8, "application/json");

                var resp = await client.SendAsync(req);
                if (resp.IsSuccessStatusCode)
                    return (true, "sent");

                var body = await resp.Content.ReadAsStringAsync();
                _logger.LogWarning("LINE push failed ({Status}) for {GroupId}: {Body}", (int)resp.StatusCode, groupId, body);
                return (false, $"LINE {(int)resp.StatusCode}: {body}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LINE push error for {GroupId}", groupId);
                return (false, ex.Message);
            }
        }
    }
}

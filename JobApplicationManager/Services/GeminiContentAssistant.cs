using System.Text;
using System.Text.Json;
using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    // Thin wrapper over the Gemini REST API — same shape as ClaudeAiService (Services/AiService.cs).
    public class GeminiContentAssistant : IContentAssistant
    {
        private const string Model = "gemini-2.5-flash-lite";
        private readonly HttpClient _http;
        private readonly string? _apiKey;

        public GeminiContentAssistant(HttpClient http, IConfiguration configuration)
        {
            _http = http;
            _http.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
            _apiKey = configuration["Gemini:ApiKey"]
                      ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        }

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

        public async Task<string> GenerateConceptBodyAsync(string title, string description, AiSettings settings, CancellationToken ct = default)
        {
            var raw = await GenerateAsync(PromptBuilder.ConceptBody(title, description, settings), settings.Temperature, ct);
            return PromptBuilder.TruncateIfWild(raw, PromptBuilder.TargetWords(settings.ConceptBodyLength, forSummary: false));
        }

        public async Task<string> SummarizeArticleAsync(string articleText, AiSettings settings, CancellationToken ct = default)
        {
            var raw = await GenerateAsync(PromptBuilder.ArticleSummary(articleText, settings), settings.Temperature, ct);
            return PromptBuilder.TruncateIfWild(raw, PromptBuilder.TargetWords(settings.ArticleSummaryLength, forSummary: true));
        }

        public Task<string> AnswerQuickQuestionAsync(string question, AiSettings settings, CancellationToken ct = default)
            => GenerateAsync(PromptBuilder.QuickAsk(question, settings), settings.Temperature, ct);

        internal static string BuildRequestBody(string prompt, double temperature) => JsonSerializer.Serialize(new
        {
            contents = new[] { new { parts = new[] { new { text = prompt } } } },
            generationConfig = new { temperature },
        });

        internal static string ExtractText(string responseJson)
        {
            using var doc = JsonDocument.Parse(responseJson);
            var candidates = doc.RootElement.GetProperty("candidates");
            if (candidates.GetArrayLength() == 0)
                throw new InvalidOperationException("Gemini returned no candidates (possibly safety-blocked).");
            return candidates[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString()
                   ?? string.Empty;
        }

        private async Task<string> GenerateAsync(string prompt, double temperature, CancellationToken ct)
        {
            if (!IsConfigured)
                throw new InvalidOperationException("Gemini API key not configured (Gemini:ApiKey or GEMINI_API_KEY).");

            using var request = new HttpRequestMessage(HttpMethod.Post, $"v1beta/models/{Model}:generateContent");
            request.Headers.Add("x-goog-api-key", _apiKey);
            request.Content = new StringContent(BuildRequestBody(prompt, temperature), Encoding.UTF8, "application/json");

            using var response = await _http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"Gemini API error {(int)response.StatusCode}: {body}");
            return ExtractText(body);
        }
    }
}

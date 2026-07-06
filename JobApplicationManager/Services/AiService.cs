using System.Text;
using System.Text.Json;

namespace JobApplicationManager.Services
{
    public interface IAiService
    {
        /// <summary>False when no API key is configured — callers should show a hint instead of a button.</summary>
        bool IsConfigured { get; }

        /// <summary>Summarizes a job description: key requirements, tech stack, red flags.</summary>
        Task<string> SummarizeJobDescriptionAsync(string jobDescription, string? userSkills = null);

        /// <summary>Extracts profile fields from raw resume text. Returns JSON-mapped values.</summary>
        Task<ResumeProfile?> ExtractResumeProfileAsync(string resumeText);

        /// <summary>Drafts a cover letter for a job description based on the user's profile.</summary>
        Task<string> GenerateCoverLetterAsync(string jobDescription, string profileSummary);
    }

    public class ResumeProfile
    {
        public string? DisplayName { get; set; }
        public string? Headline { get; set; }
        public string? Location { get; set; }
        public string? Summary { get; set; }
        public string? Skills { get; set; }
        public string? LinkedInUrl { get; set; }
        public string? GitHubUrl { get; set; }
        public string? PhoneNumber { get; set; }
    }

    /// <summary>
    /// Claude API implementation. Configure with "Anthropic:ApiKey" in appsettings /
    /// user secrets, or the ANTHROPIC_API_KEY environment variable.
    /// </summary>
    public class ClaudeAiService : IAiService
    {
        private const string Model = "claude-sonnet-5";
        private const string ApiUrl = "https://api.anthropic.com/v1/messages";

        private readonly HttpClient _http;
        private readonly string? _apiKey;

        public ClaudeAiService(HttpClient http, IConfiguration configuration)
        {
            _http = http;
            _apiKey = configuration["Anthropic:ApiKey"]
                ?? Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
        }

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

        public async Task<string> SummarizeJobDescriptionAsync(string jobDescription, string? userSkills = null)
        {
            var skillsContext = string.IsNullOrWhiteSpace(userSkills)
                ? ""
                : $"\n\nThe candidate's skills are: {userSkills}\nInclude a short 'Match' section on how well they fit.";

            var prompt = $"""
                Summarize this job description for a job seeker. Use short markdown sections:
                **Role** (one line), **Key Requirements** (bullets, max 6), **Tech Stack** (comma list),
                **Nice to Have** (bullets, max 3), **Red Flags** (bullets, only if any).{skillsContext}

                Job description:
                {jobDescription}
                """;

            return await SendAsync(prompt, maxTokens: 1024);
        }

        public async Task<ResumeProfile?> ExtractResumeProfileAsync(string resumeText)
        {
            var prompt = $"""
                Extract profile data from this resume text. Respond with ONLY a JSON object,
                no markdown fences, with these keys (use null when not found):
                displayName, headline (professional title), location, summary (2-3 sentence
                professional summary), skills (comma-separated, max 15), linkedInUrl,
                gitHubUrl, phoneNumber.

                Resume text:
                {resumeText}
                """;

            var json = await SendAsync(prompt, maxTokens: 1024);
            json = json.Trim();
            // Tolerate accidental code fences
            if (json.StartsWith("```"))
            {
                json = json.Trim('`', '\n', '\r');
                if (json.StartsWith("json")) json = json[4..];
            }

            try
            {
                return JsonSerializer.Deserialize<ResumeProfile>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (JsonException)
            {
                return null;
            }
        }

        public async Task<string> GenerateCoverLetterAsync(string jobDescription, string profileSummary)
        {
            var prompt = $"""
                Write a concise, professional cover letter (max 300 words) for this job.
                Plain text, no placeholders like [Company] — infer everything you can from
                the job description; keep the tone warm but direct, no clichés.

                Candidate profile:
                {profileSummary}

                Job description:
                {jobDescription}
                """;

            return await SendAsync(prompt, maxTokens: 1024);
        }

        private async Task<string> SendAsync(string prompt, int maxTokens)
        {
            if (!IsConfigured)
                throw new InvalidOperationException("AI is not configured. Set Anthropic:ApiKey or ANTHROPIC_API_KEY.");

            var payload = JsonSerializer.Serialize(new
            {
                model = Model,
                max_tokens = maxTokens,
                messages = new[] { new { role = "user", content = prompt } }
            });

            using var request = new HttpRequestMessage(HttpMethod.Post, ApiUrl);
            request.Headers.Add("x-api-key", _apiKey);
            request.Headers.Add("anthropic-version", "2023-06-01");
            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            using var response = await _http.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"AI request failed ({(int)response.StatusCode}): {body}");

            using var doc = JsonDocument.Parse(body);
            var sb = new StringBuilder();
            foreach (var block in doc.RootElement.GetProperty("content").EnumerateArray())
            {
                if (block.GetProperty("type").GetString() == "text")
                    sb.Append(block.GetProperty("text").GetString());
            }
            return sb.ToString();
        }
    }
}

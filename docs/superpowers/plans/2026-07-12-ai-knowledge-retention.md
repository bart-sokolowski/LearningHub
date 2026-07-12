# AI Knowledge Retention & Article Ingestion Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Extend the existing Learning Notes module into an AI-assisted Concept system with active recall + SM-2 spaced repetition, add a Gemini-backed `IContentAssistant`, an article ingestion pipeline (manual + RSS feeds + digest), and a quick-ask panel.

**Architecture:** The existing `Note` entity *becomes* the Concept (new columns, no parallel entity — existing notes, wiki-links, graph, and PDF export keep working). All AI calls go through a new `IContentAssistant` typed HttpClient (`GeminiContentAssistant`), mirroring the existing `IAiService`/`ClaudeAiService` pattern. The article pipeline is a separate service cluster (`IArticlesService`, `FeedIngestionService` BackgroundService) connected to the concept system only via a scoped `ConceptDraftService` carrier + the existing `/notes?…` prefill idiom.

**Tech Stack:** .NET 10, Blazor Web App (InteractiveServer), EF Core 10 + SQLite (DbContextFactory), ASP.NET Identity, xUnit. New packages: `SmartReader` (readability extraction), `System.ServiceModel.Syndication` (RSS/Atom).

## Global Constraints

- Every user-owned entity has `UserId`, indexed, and every service query filters by `ICurrentUserService.RequireUserIdAsync()`.
- Services: interface + impl in `Services/`, registered **Scoped** in `Startup.ConfigureServices` (`Startup.cs:60-71` region). AI clients via `services.AddHttpClient<TInterface, TImpl>()`.
- Data access: inject `IDbContextFactory<ApplicationDbContext>`, `await using var db = await _factory.CreateDbContextAsync();` per operation, `.AsNoTracking()` for reads. Never inject a scoped DbContext into components.
- Every interactive routable page: `@rendermode InteractiveServer` + `@attribute [Authorize]`. Forms: `EditForm` + `DataAnnotationsValidator` + `Input*` components. Notifications via `ToastService`.
- AI model: `gemini-2.5-flash-lite`, direct REST via HttpClient, key from `Gemini:ApiKey` config / `GEMINI_API_KEY` env var, **never in source**. All AI UI gates on `IContentAssistant.IsConfigured`.
- Dates stored UTC, displayed with `.ToLocalTime()`.
- CSS: custom utility classes on CSS vars (`--surface`, `--primary`, …); never hardcode white; bump `app.css?v=` in `Components/App.razor:16` when editing CSS. Modals are the hand-rolled `modal-backdrop-custom > modal-custom > modal-card` pattern.
- Migrations: `dotnet ef migrations add <Name> --project JobApplicationManager` from repo root; applied automatically at startup.
- Tests: xUnit in `JobApplicationManager.Tests`, focused on pure logic (repo convention). Run: `dotnet test JobApplicationManager.Tests`.
- Delete notes ONLY via `INotesService.DeleteAsync` (LinkedNote target-side FK is NoAction).
- Working dir: `D:\Personal Projects\LearningHub`. All paths below relative to `JobApplicationManager/` unless stated.

**Deliberate simplifications (ponytail):**
- Spec's `Category` enum → existing user-owned `Category` entity (already richer; no seeding, user creates them in the existing UI).
- Spec's `SummaryOptions`/`GenerationOptions` → one `AiSettings` object passed to all three methods (they'd have identical fields).
- "Streams the result" → single response populated into the editor with a spinner. Add SSE streaming (`:streamGenerateContent?alt=sse`) only if latency annoys.
- Feed articles are app-global (no `UserId`) — it's a personal install; per-user feeds when a second user cares.
- Feed items are summarized from feed-provided content, not full-page fetches (manual URL ingestion does full readability extraction).
- Manual article ingestion persists nothing until "Promote to Concept" — it's page state.
- Newsletter/IMAP sources: skipped (stretch goal per spec) — TLDR/Programming Digest web archives can be added as plain feed URLs in config if they expose RSS.

---

### Task 1: AiSettings entity, service, migration

**Files:**
- Create: `JobApplicationManager/Models/LearningHub/AiSettings.cs`
- Create: `JobApplicationManager/Services/IAiSettingsService.cs`
- Create: `JobApplicationManager/Services/AiSettingsService.cs`
- Modify: `JobApplicationManager/Data/ApplicationDbContext.cs` (DbSet + OnModelCreating)
- Modify: `JobApplicationManager/Startup.cs` (DI registration)

**Interfaces:**
- Consumes: `ICurrentUserService.RequireUserIdAsync()`, `IDbContextFactory<ApplicationDbContext>`
- Produces: `Task<AiSettings> GetAsync()` (get-or-create for current user), `Task SaveAsync(AiSettings settings)`; enums `LengthPreset`, `ResponseStyle`, `AudienceLevel` used by Tasks 2–5, 10, 14.

- [ ] **Step 1: Create the entity + enums**

```csharp
// Models/LearningHub/AiSettings.cs
using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models.LearningHub
{
    public enum LengthPreset { Short, Medium, Long }
    public enum ResponseStyle { Casual, Informative, Eli5, ConciseBullets, ExamPrep }
    public enum AudienceLevel { Beginner, Intermediate, Advanced }

    // One row per user; created lazily with defaults.
    public class AiSettings
    {
        public Guid Id { get; set; }
        public string? UserId { get; set; }
        public LengthPreset ArticleSummaryLength { get; set; } = LengthPreset.Medium;
        public LengthPreset ConceptBodyLength { get; set; } = LengthPreset.Medium;
        public ResponseStyle ResponseStyle { get; set; } = ResponseStyle.Informative;
        public AudienceLevel AudienceLevel { get; set; } = AudienceLevel.Intermediate;
        public bool IncludeCodeExamples { get; set; } = true;
        [MaxLength(30)]
        public string DefaultCodeLanguage { get; set; } = "csharp";
        public bool IncludeRealWorldContext { get; set; } = true;
        [Range(0.0, 2.0)]
        public double Temperature { get; set; } = 0.7;
    }
}
```

- [ ] **Step 2: Register in DbContext**

In `Data/ApplicationDbContext.cs` add alongside the existing expression-bodied DbSets:

```csharp
public DbSet<AiSettings> AiSettings => Set<AiSettings>();
```

In `OnModelCreating`, following the existing user-owned pattern (see the `Category` block at `ApplicationDbContext.cs:83+`):

```csharp
builder.Entity<AiSettings>(e =>
{
    e.HasIndex(x => x.UserId).IsUnique();
    e.HasOne<ApplicationUser>()
        .WithMany()
        .HasForeignKey(x => x.UserId)
        .OnDelete(DeleteBehavior.Cascade);
});
```

- [ ] **Step 3: Create the service**

```csharp
// Services/IAiSettingsService.cs
using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public interface IAiSettingsService
    {
        Task<AiSettings> GetAsync();       // get-or-create defaults for current user
        Task SaveAsync(AiSettings settings);
    }
}
```

```csharp
// Services/AiSettingsService.cs
using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using Microsoft.EntityFrameworkCore;

namespace JobApplicationManager.Services
{
    public class AiSettingsService : IAiSettingsService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentUserService _currentUser;

        public AiSettingsService(IDbContextFactory<ApplicationDbContext> factory, ICurrentUserService currentUser)
        {
            _factory = factory;
            _currentUser = currentUser;
        }

        public async Task<AiSettings> GetAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var existing = await db.AiSettings.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId);
            if (existing is not null) return existing;

            var created = new AiSettings { Id = Guid.NewGuid(), UserId = userId };
            db.AiSettings.Add(created);
            await db.SaveChangesAsync();
            return created;
        }

        public async Task SaveAsync(AiSettings settings)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var existing = await db.AiSettings.FirstOrDefaultAsync(s => s.UserId == userId)
                ?? throw new InvalidOperationException("Settings row missing — call GetAsync first.");
            existing.ArticleSummaryLength = settings.ArticleSummaryLength;
            existing.ConceptBodyLength = settings.ConceptBodyLength;
            existing.ResponseStyle = settings.ResponseStyle;
            existing.AudienceLevel = settings.AudienceLevel;
            existing.IncludeCodeExamples = settings.IncludeCodeExamples;
            existing.DefaultCodeLanguage = settings.DefaultCodeLanguage;
            existing.IncludeRealWorldContext = settings.IncludeRealWorldContext;
            existing.Temperature = Math.Clamp(settings.Temperature, 0.0, 2.0);
            await db.SaveChangesAsync();
        }
    }
}
```

- [ ] **Step 4: Register DI + migration**

In `Startup.cs` next to the other scoped services:

```csharp
services.AddScoped<IAiSettingsService, AiSettingsService>();
```

Run:
```bash
cd "D:\Personal Projects\LearningHub"
dotnet ef migrations add AddAiSettings --project JobApplicationManager
dotnet build
```
Expected: migration created with `AiSettings` table, build succeeds.

- [ ] **Step 5: Commit**

```bash
git add -A && git commit -m "feat: AiSettings entity + service (per-user AI generation settings)"
```

---

### Task 2: PromptBuilder (pure, TDD)

**Files:**
- Create: `JobApplicationManager/Services/PromptBuilder.cs`
- Test: `JobApplicationManager.Tests/PromptBuilderTests.cs`

**Interfaces:**
- Consumes: `AiSettings`, `LengthPreset`, `ResponseStyle`, `AudienceLevel` (Task 1)
- Produces: `static string ConceptBody(string title, string description, AiSettings s)`, `static string ArticleSummary(string articleText, AiSettings s)`, `static string QuickAsk(string question, AiSettings s)`, `static int TargetWords(LengthPreset preset, bool forSummary)`, `static string TruncateIfWild(string text, int targetWords)` — used by Task 3's client and testable without HTTP.

- [ ] **Step 1: Write the failing tests**

```csharp
// JobApplicationManager.Tests/PromptBuilderTests.cs
using JobApplicationManager.Models.LearningHub;
using JobApplicationManager.Services;
using Xunit;

public class PromptBuilderTests
{
    private static AiSettings Defaults() => new();

    [Fact]
    public void ConceptBody_interpolates_title_description_and_settings()
    {
        var s = Defaults();
        s.ResponseStyle = ResponseStyle.ExamPrep;
        s.AudienceLevel = AudienceLevel.Advanced;
        s.IncludeCodeExamples = true;
        s.DefaultCodeLanguage = "python";

        var p = PromptBuilder.ConceptBody("Dependency Injection", "How DI containers resolve object graphs", s);

        Assert.Contains("Dependency Injection", p);
        Assert.Contains("How DI containers resolve object graphs", p);
        Assert.Contains("advanced", p, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("python", p, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("350", p); // Medium body target
        Assert.Contains("HTML", p); // output-format instruction for the Quill editor
    }

    [Fact]
    public void ConceptBody_omits_code_examples_when_disabled()
    {
        var s = Defaults();
        s.IncludeCodeExamples = false;
        var p = PromptBuilder.ConceptBody("T", "D", s);
        Assert.Contains("Do not include code examples", p);
    }

    [Fact]
    public void ConceptBody_includes_real_world_context_line_when_enabled()
    {
        var s = Defaults();
        s.IncludeRealWorldContext = true;
        var p = PromptBuilder.ConceptBody("T", "D", s);
        Assert.Contains("production", p, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(LengthPreset.Short, false, 150)]
    [InlineData(LengthPreset.Medium, false, 350)]
    [InlineData(LengthPreset.Long, false, 700)]
    [InlineData(LengthPreset.Short, true, 60)]
    [InlineData(LengthPreset.Medium, true, 120)]
    [InlineData(LengthPreset.Long, true, 250)]
    public void TargetWords_presets(LengthPreset preset, bool forSummary, int expected)
        => Assert.Equal(expected, PromptBuilder.TargetWords(preset, forSummary));

    [Fact]
    public void TruncateIfWild_leaves_reasonable_output_alone()
    {
        var text = string.Join(" ", Enumerable.Repeat("word", 200)) + ".";
        Assert.Equal(text, PromptBuilder.TruncateIfWild(text, 150)); // < 3x target
    }

    [Fact]
    public void TruncateIfWild_cuts_at_sentence_boundary_when_3x_over()
    {
        var sentence = string.Join(" ", Enumerable.Repeat("w", 100)) + ".";
        var text = string.Join(" ", Enumerable.Repeat(sentence, 10)); // 1000 words, target 100
        var result = PromptBuilder.TruncateIfWild(text, 100);
        Assert.True(result.Split(' ').Length <= 300);
        Assert.EndsWith(".", result.TrimEnd());
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `dotnet test JobApplicationManager.Tests --filter PromptBuilderTests`
Expected: FAIL — `PromptBuilder` does not exist.

- [ ] **Step 3: Implement**

```csharp
// Services/PromptBuilder.cs
using System.Text;
using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    // Pure prompt construction — no HTTP, fully unit-testable (same idea as Momentum.cs).
    public static class PromptBuilder
    {
        public static int TargetWords(LengthPreset preset, bool forSummary) => (preset, forSummary) switch
        {
            (LengthPreset.Short, false) => 150,
            (LengthPreset.Medium, false) => 350,
            (LengthPreset.Long, false) => 700,
            (LengthPreset.Short, true) => 60,
            (LengthPreset.Medium, true) => 120,
            _ => 250,
        };

        private static string StyleLine(ResponseStyle style) => style switch
        {
            ResponseStyle.Casual => "Write in a casual, conversational tone.",
            ResponseStyle.Eli5 => "Explain like I'm five: simple words, everyday analogies.",
            ResponseStyle.ConciseBullets => "Be concise. Prefer bullet lists over prose.",
            ResponseStyle.ExamPrep => "Write as interview/exam preparation: crisp definitions, common follow-up questions, pitfalls.",
            _ => "Write in an informative, technically precise tone.",
        };

        private static void AppendCommon(StringBuilder sb, AiSettings s, int targetWords)
        {
            sb.AppendLine(StyleLine(s.ResponseStyle));
            sb.AppendLine($"Target audience: {s.AudienceLevel.ToString().ToLowerInvariant()} developer.");
            sb.AppendLine($"Aim for roughly {targetWords} words.");
            sb.AppendLine(s.IncludeCodeExamples
                ? $"Include short code examples in {s.DefaultCodeLanguage} where they aid understanding."
                : "Do not include code examples.");
            if (s.IncludeRealWorldContext)
                sb.AppendLine("Briefly mention where this commonly bites people in production or interviews.");
        }

        public static string ConceptBody(string title, string description, AiSettings s)
        {
            var sb = new StringBuilder();
            sb.AppendLine("You are writing the body of a study note (a 'concept') for a developer's personal knowledge base.");
            sb.AppendLine($"Concept title: {title}");
            sb.AppendLine($"Author's short description: {description}");
            AppendCommon(sb, s, TargetWords(s.ConceptBodyLength, forSummary: false));
            sb.AppendLine("Respond with simple HTML only (p, ul, ol, li, h3, strong, em, pre, code). No markdown, no <html> or <body> tags.");
            return sb.ToString();
        }

        public static string ArticleSummary(string articleText, AiSettings s)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Summarize the following article for a developer's reading digest.");
            AppendCommon(sb, s, TargetWords(s.ArticleSummaryLength, forSummary: true));
            sb.AppendLine("Respond in plain text (no markdown, no HTML).");
            sb.AppendLine("--- ARTICLE ---");
            sb.AppendLine(articleText);
            return sb.ToString();
        }

        public static string QuickAsk(string question, AiSettings s)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Answer the developer's question directly and briefly.");
            sb.AppendLine(StyleLine(s.ResponseStyle));
            sb.AppendLine($"Target audience: {s.AudienceLevel.ToString().ToLowerInvariant()} developer.");
            sb.AppendLine("Respond with simple HTML only (p, ul, li, pre, code). No markdown.");
            sb.AppendLine($"Question: {question}");
            return sb.ToString();
        }

        // Sanity check: only intervene when output is wildly (>3x) over target; cut at last sentence end.
        public static string TruncateIfWild(string text, int targetWords)
        {
            var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length <= targetWords * 3) return text;
            var cut = string.Join(' ', words.Take(targetWords * 3));
            var lastStop = cut.LastIndexOfAny(new[] { '.', '!', '?' });
            return lastStop > 0 ? cut[..(lastStop + 1)] : cut;
        }
    }
}
```

- [ ] **Step 4: Run tests — expect PASS**

Run: `dotnet test JobApplicationManager.Tests --filter PromptBuilderTests`
Expected: all PASS.

- [ ] **Step 5: Commit**

```bash
git add -A && git commit -m "feat: PromptBuilder — settings-driven prompt templates with truncation guard"
```

---

### Task 3: IContentAssistant + GeminiContentAssistant

**Files:**
- Create: `JobApplicationManager/Services/IContentAssistant.cs`
- Create: `JobApplicationManager/Services/GeminiContentAssistant.cs`
- Modify: `JobApplicationManager/Startup.cs`
- Modify: `JobApplicationManager/appsettings.json` (empty placeholder key)
- Test: `JobApplicationManager.Tests/GeminiPayloadTests.cs`

**Interfaces:**
- Consumes: `PromptBuilder` (Task 2), `AiSettings` (Task 1)
- Produces (used by Tasks 5, 10, 12, 14):

```csharp
public interface IContentAssistant
{
    bool IsConfigured { get; }
    Task<string> GenerateConceptBodyAsync(string title, string description, AiSettings settings, CancellationToken ct = default);
    Task<string> SummarizeArticleAsync(string articleText, AiSettings settings, CancellationToken ct = default);
    Task<string> AnswerQuickQuestionAsync(string question, AiSettings settings, CancellationToken ct = default);
}
```

- [ ] **Step 1: Write the failing payload test**

Keep HTTP out of tests (repo convention: pure logic only). Make the request-body builder `internal static` and test it.

Add to `JobApplicationManager/JobApplicationManager.csproj` if not present:
```xml
<ItemGroup>
  <InternalsVisibleTo Include="JobApplicationManager.Tests" />
</ItemGroup>
```

```csharp
// JobApplicationManager.Tests/GeminiPayloadTests.cs
using System.Text.Json;
using JobApplicationManager.Services;
using Xunit;

public class GeminiPayloadTests
{
    [Fact]
    public void BuildRequestBody_shapes_gemini_generateContent_json()
    {
        var json = GeminiContentAssistant.BuildRequestBody("hello", temperature: 0.4);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal("hello", root.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.Equal(0.4, root.GetProperty("generationConfig").GetProperty("temperature").GetDouble());
    }

    [Fact]
    public void ExtractText_reads_first_candidate()
    {
        var response = """{"candidates":[{"content":{"parts":[{"text":"answer"}]}}]}""";
        Assert.Equal("answer", GeminiContentAssistant.ExtractText(response));
    }

    [Fact]
    public void ExtractText_throws_useful_error_on_empty_candidates()
    {
        var response = """{"candidates":[]}""";
        Assert.Throws<InvalidOperationException>(() => GeminiContentAssistant.ExtractText(response));
    }
}
```

- [ ] **Step 2: Run — expect FAIL** (`GeminiContentAssistant` missing).

- [ ] **Step 3: Implement**

```csharp
// Services/IContentAssistant.cs
using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public interface IContentAssistant
    {
        bool IsConfigured { get; }
        Task<string> GenerateConceptBodyAsync(string title, string description, AiSettings settings, CancellationToken ct = default);
        Task<string> SummarizeArticleAsync(string articleText, AiSettings settings, CancellationToken ct = default);
        Task<string> AnswerQuickQuestionAsync(string question, AiSettings settings, CancellationToken ct = default);
    }
}
```

```csharp
// Services/GeminiContentAssistant.cs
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
```

- [ ] **Step 4: Register + config placeholder**

In `Startup.cs`, next to the other typed clients:

```csharp
services.AddHttpClient<IContentAssistant, GeminiContentAssistant>();
```

In `appsettings.json` add (empty — real key goes in user-secrets or env var):

```json
"Gemini": { "ApiKey": "" }
```

For local dev: `dotnet user-secrets set "Gemini:ApiKey" "<key>" --project JobApplicationManager` (add `<UserSecretsId>` to csproj if missing) or set `GEMINI_API_KEY`.

- [ ] **Step 5: Run tests + build — expect PASS**

Run: `dotnet test JobApplicationManager.Tests --filter GeminiPayloadTests` then `dotnet build`.

- [ ] **Step 6: Commit**

```bash
git add -A && git commit -m "feat: IContentAssistant + Gemini REST client (gemini-2.5-flash-lite)"
```

---

### Task 4: AI Settings page

**Files:**
- Create: `JobApplicationManager/Components/Pages/AiSettingsPage.razor`
- Modify: `JobApplicationManager/Components/Layout/NavMenu.razor` (add link)

**Interfaces:**
- Consumes: `IAiSettingsService` (Task 1), `ToastService`

- [ ] **Step 1: Create the page**

Follow the form conventions of existing pages (`EditForm` + `DataAnnotationsValidator`, `form-container > form-wrapper` classes):

```razor
@page "/ai-settings"
@rendermode InteractiveServer
@attribute [Authorize]
@using JobApplicationManager.Models.LearningHub
@using JobApplicationManager.Services
@inject IAiSettingsService SettingsService
@inject ToastService Toast

<PageTitle>AI Settings</PageTitle>

<div class="form-container">
    <div class="form-wrapper">
        <h1>AI Settings</h1>
        @if (settings is null)
        {
            <p>Loading…</p>
        }
        else
        {
            <EditForm Model="settings" OnValidSubmit="SaveAsync">
                <DataAnnotationsValidator />
                <ValidationSummary />

                <div class="form-group">
                    <label>Concept body length</label>
                    <InputSelect @bind-Value="settings.ConceptBodyLength">
                        @foreach (var v in Enum.GetValues<LengthPreset>()) { <option value="@v">@v</option> }
                    </InputSelect>
                </div>
                <div class="form-group">
                    <label>Article summary length</label>
                    <InputSelect @bind-Value="settings.ArticleSummaryLength">
                        @foreach (var v in Enum.GetValues<LengthPreset>()) { <option value="@v">@v</option> }
                    </InputSelect>
                </div>
                <div class="form-group">
                    <label>Response style</label>
                    <InputSelect @bind-Value="settings.ResponseStyle">
                        @foreach (var v in Enum.GetValues<ResponseStyle>()) { <option value="@v">@v</option> }
                    </InputSelect>
                </div>
                <div class="form-group">
                    <label>Audience level</label>
                    <InputSelect @bind-Value="settings.AudienceLevel">
                        @foreach (var v in Enum.GetValues<AudienceLevel>()) { <option value="@v">@v</option> }
                    </InputSelect>
                </div>
                <div class="form-group">
                    <label><InputCheckbox @bind-Value="settings.IncludeCodeExamples" /> Include code examples</label>
                    <InputText @bind-Value="settings.DefaultCodeLanguage" placeholder="csharp" disabled="@(!settings.IncludeCodeExamples)" />
                </div>
                <div class="form-group">
                    <label><InputCheckbox @bind-Value="settings.IncludeRealWorldContext" /> Include real-world/interview context</label>
                </div>
                <div class="form-group">
                    <label>Creativity (temperature): @settings.Temperature.ToString("0.0")</label>
                    <input type="range" min="0" max="2" step="0.1" @bind="settings.Temperature" @bind:event="oninput" />
                </div>

                <button type="submit" class="action-btn">Save</button>
            </EditForm>
        }
    </div>
</div>

@code {
    private AiSettings? settings;

    protected override async Task OnInitializedAsync() => settings = await SettingsService.GetAsync();

    private async Task SaveAsync()
    {
        await SettingsService.SaveAsync(settings!);
        Toast.ShowSuccess("AI settings saved");
    }
}
```

- [ ] **Step 2: Add nav link**

In `Components/Layout/NavMenu.razor`, after the Notes link (lines 34-37), following the exact same markup pattern:

```razor
<NavLink class="nav-item" href="/ai-settings">
    <span class="nav-text">AI Settings</span>
    <span class="nav-indicator"></span>
</NavLink>
```

- [ ] **Step 3: Verify manually**

Run: `dotnet run --project JobApplicationManager`, log in, open `/ai-settings`, change a value, Save, refresh — value persists. (No unit test: pure UI over an already-tested service; repo convention.)

- [ ] **Step 4: Commit**

```bash
git add -A && git commit -m "feat: in-app AI settings page"
```

---

### Task 5: Note → Concept fields + Generate Body flow

**Files:**
- Modify: `JobApplicationManager/Models/LearningHub/Note.cs`
- Modify: `JobApplicationManager/Data/ApplicationDbContext.cs`
- Modify: `JobApplicationManager/Services/NotesService.cs` (WasEdited tracking)
- Modify: `JobApplicationManager/Components/Pages/NoteDashboard.razor` (create modal)
- Modify: `JobApplicationManager/Components/Pages/NoteDetails.razor` (edit modal)
- Modify: `JobApplicationManager/wwwroot/js/editor.js` (add `setRichEditorHtml`)

**Interfaces:**
- Consumes: `IContentAssistant.GenerateConceptBodyAsync` (Task 3), `IAiSettingsService.GetAsync()` (Task 1), `RichTextEditor.GetHtmlAsync()` (existing)
- Produces: `Note.Summary` (string?, short user-written description), `Note.IsAiGenerated` (bool), `Note.WasEdited` (bool), `Note.RequireRecall` (bool — used by Tasks 6, 8). JS: `window.setRichEditorHtml(id, html)`.

- [ ] **Step 1: Extend the entity**

Add to `Models/LearningHub/Note.cs` (after `Tags`):

```csharp
// Concept extension: short user-written description; Description remains the long rich-HTML body
[MaxLength(500)]
public string? Summary { get; set; }

// True when the body came from the AI assistant; WasEdited flips when the user changes it afterwards
public bool IsAiGenerated { get; set; }
public bool WasEdited { get; set; }

// Active recall: when true, viewing/reviewing hides the body until the user submits their own attempt
public bool RequireRecall { get; set; }
```

No `OnModelCreating` changes needed (scalars with data annotations). Run:

```bash
dotnet ef migrations add NoteConceptFields --project JobApplicationManager
dotnet build
```

- [ ] **Step 2: WasEdited tracking in NotesService**

In `NotesService.UpdateAsync`, before saving, where the existing entity's fields are copied from the incoming note, add:

```csharp
if (existing.IsAiGenerated && existing.Description != sanitizedDescription)
    existing.WasEdited = true;
```

(`sanitizedDescription` = whatever local the method already uses for the sanitized body; match the actual variable name in `NotesService.cs`.) Also copy the new fields: `Summary`, `RequireRecall` (and `IsAiGenerated` only in `CreateAsync` — updates never un-set it).

- [ ] **Step 3: Add `setRichEditorHtml` to editor.js**

In `wwwroot/js/editor.js`, next to `getRichEditorHtml`, matching its existing style of instance lookup:

```javascript
export function setRichEditorHtml(id, html) {
    const q = editors[id]; // match the module's actual instance-map name
    if (!q) return;
    q.clipboard.dangerouslyPasteHTML(html);
}
```

(Read `editor.js` first — mirror however `getRichEditorHtml` resolves its Quill instance, and export/attach the same way.) Add a matching public method on `Components/Shared/RichTextEditor.razor`:

```csharp
public async Task SetHtmlAsync(string html)
    => await JS.InvokeVoidAsync("setRichEditorHtml", editorId, html);
```

(Match the component's actual JS-invoke style — it may use a module import rather than global functions.)

- [ ] **Step 4: Add Summary field + Generate Body button to the create modal (NoteDashboard.razor)**

In the create-note modal form, add after the Title input:

```razor
<div class="form-group">
    <label>Short description</label>
    <InputText @bind-Value="newNote.Summary" placeholder="One or two sentences in your own words" />
</div>
<div class="form-group">
    <label><InputCheckbox @bind-Value="newNote.RequireRecall" /> Active recall: make me write my own explanation before revealing the body</label>
</div>
```

Above the `RichTextEditor`, add the AI button (gated, per convention):

```razor
@if (Assistant.IsConfigured)
{
    <button type="button" class="action-btn" disabled="@(generating || string.IsNullOrWhiteSpace(newNote.Title))"
            @onclick="GenerateBodyAsync">
        @(generating ? "Generating…" : "✨ Generate Body")
    </button>
}
```

`@code` additions (inject `IContentAssistant Assistant` and `IAiSettingsService AiSettingsService`; `editorRef` is the existing `RichTextEditor` `@ref`):

```csharp
private bool generating;

private async Task GenerateBodyAsync()
{
    generating = true;
    try
    {
        var settings = await AiSettingsService.GetAsync();
        var html = await Assistant.GenerateConceptBodyAsync(
            newNote.Title, newNote.Summary ?? string.Empty, settings);
        await editorRef!.SetHtmlAsync(html);   // populates the editable editor — user reviews, edits, submits
        newNote.IsAiGenerated = true;
        newNote.WasEdited = false;
    }
    catch (Exception ex)
    {
        Toast.ShowError($"Generation failed: {ex.Message}");
    }
    finally { generating = false; }
}
```

Nothing is auto-saved: the generated HTML lands in the Quill editor and only persists when the user submits the existing form (which already reads the editor via `GetHtmlAsync()`).

- [ ] **Step 5: Same additions to the edit modal in NoteDetails.razor** (Summary input, RequireRecall checkbox, Generate Body button with identical handler operating on the edited note).

- [ ] **Step 6: Show AI provenance on the detail page**

In `NoteDetails.razor` near the title, add a small badge:

```razor
@if (note.IsAiGenerated)
{
    <span class="tag-chip" title="Body was AI-generated">@(note.WasEdited ? "AI + edited" : "AI-generated")</span>
}
```

- [ ] **Step 7: Verify**

`dotnet run --project JobApplicationManager` → create a note with Title + Summary → Generate Body → text appears in editor → edit it → save → reopen: body saved, badge shows. Then `dotnet test JobApplicationManager.Tests` (existing suites still green).

- [ ] **Step 8: Commit**

```bash
git add -A && git commit -m "feat: Note becomes Concept — summary, AI provenance flags, Generate Body flow"
```

---

### Task 6: Active recall reveal on NoteDetails

**Files:**
- Modify: `JobApplicationManager/Components/Pages/NoteDetails.razor`

**Interfaces:**
- Consumes: `Note.RequireRecall` (Task 5)
- Produces: the recall-attempt UI pattern (markup + state) reused conceptually by Task 8's review page.

- [ ] **Step 1: Gate the body render**

In `NoteDetails.razor`, wrap the existing body render (`@((MarkupString)note.Description)` inside `.rich-content`) with:

```razor
@if (note.RequireRecall && !recallRevealed)
{
    <div class="form-group">
        <label>Write your own explanation first, then reveal:</label>
        <textarea class="form-control" rows="6" @bind="recallAttempt"
                  placeholder="What do you remember about @note.Title?"></textarea>
        <button class="action-btn" disabled="@string.IsNullOrWhiteSpace(recallAttempt)"
                @onclick="() => recallRevealed = true">Reveal saved body</button>
        <button class="action-btn" @onclick="() => { recallAttempt = \"(skipped)\"; recallRevealed = true; }">Skip</button>
    </div>
}
else
{
    @if (note.RequireRecall && !string.IsNullOrWhiteSpace(recallAttempt) && recallAttempt != "(skipped)")
    {
        <div class="content-grid">
            <div>
                <h3>Your attempt</h3>
                <p style="white-space: pre-wrap">@recallAttempt</p>
            </div>
            <div>
                <h3>Saved body</h3>
                <div class="rich-content">@((MarkupString)note.Description)</div>
            </div>
        </div>
    }
    else
    {
        <div class="rich-content">@((MarkupString)note.Description)</div>
    }
}
```

`@code` additions:

```csharp
private string recallAttempt = string.Empty;
private bool recallRevealed;
```

The attempt is deliberately not persisted — spec: forced retrieval before reveal, no grading. Match the exact existing wrapper markup around `.rich-content` when editing; reuse `content-grid` for the side-by-side (existing class).

- [ ] **Step 2: Verify** — toggle RequireRecall on a note, open it: body hidden until attempt submitted; side-by-side then shows. Non-recall notes unchanged.

- [ ] **Step 3: Commit**

```bash
git add -A && git commit -m "feat: active recall — write-before-reveal on note details"
```

---

### Task 7: ReviewRecord + SM-2 algorithm (TDD)

**Files:**
- Create: `JobApplicationManager/Models/LearningHub/ReviewRecord.cs`
- Create: `JobApplicationManager/Services/Sm2.cs`
- Create: `JobApplicationManager/Services/IReviewService.cs`
- Create: `JobApplicationManager/Services/ReviewService.cs`
- Modify: `JobApplicationManager/Data/ApplicationDbContext.cs`
- Modify: `JobApplicationManager/Startup.cs`
- Test: `JobApplicationManager.Tests/Sm2Tests.cs`

**Interfaces:**
- Consumes: `Note` (Task 5), factory + current-user patterns
- Produces (used by Task 8):

```csharp
public interface IReviewService
{
    Task<List<Note>> GetDueAsync();                       // due records + notes never reviewed
    Task RecordReviewAsync(Guid noteId, int quality);     // quality 1-5; upserts ReviewRecord via Sm2
    Task<ReviewDashboard> GetDashboardAsync();
}
public record CategoryConfidence(string CategoryName, double AverageConfidence, int NoteCount);
public record ReviewDashboard(int DueTodayCount, int TotalTracked, List<CategoryConfidence> ByCategory);
// Sm2:
public static Sm2.Result Next(int quality, int repetitions, double easeFactor, int intervalDays);
public record Sm2.Result(int IntervalDays, double EaseFactor, int Repetitions);
```

- [ ] **Step 1: Write the failing SM-2 tests**

```csharp
// JobApplicationManager.Tests/Sm2Tests.cs
using JobApplicationManager.Services;
using Xunit;

public class Sm2Tests
{
    [Fact]
    public void First_successful_review_gives_one_day()
    {
        var r = Sm2.Next(quality: 4, repetitions: 0, easeFactor: 2.5, intervalDays: 0);
        Assert.Equal(1, r.IntervalDays);
        Assert.Equal(1, r.Repetitions);
    }

    [Fact]
    public void Second_successful_review_gives_six_days()
    {
        var r = Sm2.Next(4, 1, 2.5, 1);
        Assert.Equal(6, r.IntervalDays);
        Assert.Equal(2, r.Repetitions);
    }

    [Fact]
    public void Third_review_multiplies_interval_by_ease()
    {
        var r = Sm2.Next(5, 2, 2.5, 6);
        Assert.True(r.IntervalDays >= 15); // ~6 * 2.5+
        Assert.Equal(3, r.Repetitions);
    }

    [Fact]
    public void Failed_recall_resets_to_one_day_and_zero_reps()
    {
        var r = Sm2.Next(quality: 1, repetitions: 5, easeFactor: 2.5, intervalDays: 30);
        Assert.Equal(1, r.IntervalDays);
        Assert.Equal(0, r.Repetitions);
        Assert.True(r.EaseFactor < 2.5);
    }

    [Fact]
    public void Ease_factor_never_drops_below_1_3()
    {
        var ef = 1.3;
        for (var i = 0; i < 10; i++)
            ef = Sm2.Next(1, 0, ef, 1).EaseFactor;
        Assert.True(ef >= 1.3);
    }

    [Fact]
    public void Low_pass_quality_reduces_ease_high_raises_it()
    {
        Assert.True(Sm2.Next(3, 2, 2.5, 6).EaseFactor < 2.5);
        Assert.True(Sm2.Next(5, 2, 2.5, 6).EaseFactor > 2.5);
    }
}
```

- [ ] **Step 2: Run — expect FAIL** (`Sm2` missing).

- [ ] **Step 3: Implement Sm2**

```csharp
// Services/Sm2.cs
namespace JobApplicationManager.Services
{
    // SM-2 spaced repetition (SuperMemo). Pure & static, same style as Momentum.cs.
    // quality: 1-5 from the UI; <3 counts as a lapse.
    public static class Sm2
    {
        public record Result(int IntervalDays, double EaseFactor, int Repetitions);

        public static Result Next(int quality, int repetitions, double easeFactor, int intervalDays)
        {
            quality = Math.Clamp(quality, 1, 5);
            if (quality < 3)
                return new Result(1, Math.Max(1.3, easeFactor - 0.2), 0);

            var ef = Math.Max(1.3, easeFactor + (0.1 - (5 - quality) * (0.08 + (5 - quality) * 0.02)));
            var interval = repetitions switch
            {
                0 => 1,
                1 => 6,
                _ => Math.Max(1, (int)Math.Round(intervalDays * ef)),
            };
            return new Result(interval, ef, repetitions + 1);
        }
    }
}
```

- [ ] **Step 4: Run — expect PASS.**

- [ ] **Step 5: Entity + EF config + migration**

```csharp
// Models/LearningHub/ReviewRecord.cs
namespace JobApplicationManager.Models.LearningHub
{
    public class ReviewRecord
    {
        public Guid Id { get; set; }
        public Guid NoteId { get; set; }
        public DateTime? LastReviewedDate { get; set; }
        public DateTime NextDueDate { get; set; } = DateTime.UtcNow;
        public double EaseFactor { get; set; } = 2.5;
        public int IntervalDays { get; set; }
        public int Repetitions { get; set; }
        public int? ConfidenceScore { get; set; } // last 1-5 rating
        public Note? Note { get; set; }
    }
}
```

DbContext: `public DbSet<ReviewRecord> ReviewRecords => Set<ReviewRecord>();` and in `OnModelCreating`:

```csharp
builder.Entity<ReviewRecord>(e =>
{
    e.HasIndex(x => x.NoteId).IsUnique();
    e.HasIndex(x => x.NextDueDate);
    e.HasOne(x => x.Note).WithOne().HasForeignKey<ReviewRecord>(x => x.NoteId)
        .OnDelete(DeleteBehavior.Cascade);
});
```

**Important:** `NotesService.DeleteAsync` manually deletes target-side `LinkedNote` rows before removing a note; ReviewRecord cascades off Note so no change needed there — but verify delete still works after migration.

```bash
dotnet ef migrations add AddReviewRecords --project JobApplicationManager
dotnet build
```

- [ ] **Step 6: ReviewService**

```csharp
// Services/IReviewService.cs
using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public record CategoryConfidence(string CategoryName, double AverageConfidence, int NoteCount);
    public record ReviewDashboard(int DueTodayCount, int TotalTracked, List<CategoryConfidence> ByCategory);

    public interface IReviewService
    {
        Task<List<Note>> GetDueAsync();
        Task RecordReviewAsync(Guid noteId, int quality);
        Task<ReviewDashboard> GetDashboardAsync();
    }
}
```

```csharp
// Services/ReviewService.cs
using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using Microsoft.EntityFrameworkCore;

namespace JobApplicationManager.Services
{
    public class ReviewService : IReviewService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentUserService _currentUser;

        public ReviewService(IDbContextFactory<ApplicationDbContext> factory, ICurrentUserService currentUser)
        {
            _factory = factory;
            _currentUser = currentUser;
        }

        public async Task<List<Note>> GetDueAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var now = DateTime.UtcNow;
            // Due = has a record past its date, OR never reviewed at all.
            return await db.Notes.AsNoTracking()
                .Where(n => n.UserId == userId)
                .Include(n => n.Category)
                .Where(n => db.ReviewRecords
                    .Where(r => r.NoteId == n.Id)
                    .All(r => r.NextDueDate <= now))   // vacuously true when no record exists
                .OrderBy(n => n.CreatedDateTime)
                .ToListAsync();
        }

        public async Task RecordReviewAsync(Guid noteId, int quality)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var owned = await db.Notes.AnyAsync(n => n.Id == noteId && n.UserId == userId);
            if (!owned) return;

            var record = await db.ReviewRecords.FirstOrDefaultAsync(r => r.NoteId == noteId)
                ?? db.ReviewRecords.Add(new ReviewRecord { Id = Guid.NewGuid(), NoteId = noteId }).Entity;

            var next = Sm2.Next(quality, record.Repetitions, record.EaseFactor, record.IntervalDays);
            record.LastReviewedDate = DateTime.UtcNow;
            record.NextDueDate = DateTime.UtcNow.AddDays(next.IntervalDays);
            record.EaseFactor = next.EaseFactor;
            record.IntervalDays = next.IntervalDays;
            record.Repetitions = next.Repetitions;
            record.ConfidenceScore = quality;
            await db.SaveChangesAsync();
        }

        public async Task<ReviewDashboard> GetDashboardAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var now = DateTime.UtcNow;

            var records = await db.ReviewRecords.AsNoTracking()
                .Where(r => r.Note!.UserId == userId)
                .Select(r => new { r.NextDueDate, r.ConfidenceScore, CategoryName = r.Note!.Category!.CategoryName })
                .ToListAsync();

            var neverReviewed = await db.Notes.AsNoTracking()
                .CountAsync(n => n.UserId == userId && !db.ReviewRecords.Any(r => r.NoteId == n.Id));

            var byCategory = records
                .Where(r => r.ConfidenceScore.HasValue)
                .GroupBy(r => r.CategoryName)
                .Select(g => new CategoryConfidence(g.Key, Math.Round(g.Average(x => x.ConfidenceScore!.Value), 2), g.Count()))
                .OrderBy(c => c.AverageConfidence)
                .ToList();

            return new ReviewDashboard(
                DueTodayCount: records.Count(r => r.NextDueDate <= now) + neverReviewed,
                TotalTracked: records.Count + neverReviewed,
                ByCategory: byCategory);
        }
    }
}
```

Register in `Startup.cs`: `services.AddScoped<IReviewService, ReviewService>();`

- [ ] **Step 7: Build + full test run — expect PASS.** `dotnet build` and `dotnet test JobApplicationManager.Tests`.

- [ ] **Step 8: Commit**

```bash
git add -A && git commit -m "feat: SM-2 spaced repetition — ReviewRecord entity + ReviewService"
```

---

### Task 8: Review page rework + dashboard

**Files:**
- Modify: `JobApplicationManager/Components/Pages/NotesReview.razor`

**Interfaces:**
- Consumes: `IReviewService` (Task 7), active-recall pattern (Task 6), `HtmlText.ToPlainText` (existing)

- [ ] **Step 1: Rework NotesReview.razor**

Read the existing file first — keep its route (`/notes/review`), layout classes, and card styling; replace the `IsFlashcard`-driven deck with the due-driven flow. New structure:

```razor
@page "/notes/review"
@rendermode InteractiveServer
@attribute [Authorize]
@using JobApplicationManager.Models.LearningHub
@using JobApplicationManager.Services
@inject IReviewService ReviewService

<PageTitle>Review</PageTitle>

<div class="applications-container">
    <div class="page-header"><h1>Review</h1></div>

    @* ── Dashboard ── *@
    @if (dashboard is not null)
    {
        <div class="controls-bar">
            <div class="stat-card"><strong>@dashboard.DueTodayCount</strong> due today</div>
            <div class="stat-card"><strong>@dashboard.TotalTracked</strong> tracked</div>
        </div>
        <table class="confidence-table">
            <thead><tr><th>Category</th><th>Avg confidence</th><th>Reviewed</th></tr></thead>
            <tbody>
                @foreach (var c in dashboard.ByCategory)
                {
                    <tr><td>@c.CategoryName</td><td>@c.AverageConfidence / 5</td><td>@c.NoteCount</td></tr>
                }
            </tbody>
        </table>
    }

    @* ── Flashcard flow ── *@
    @if (current is null)
    {
        <p>🎉 Nothing due. Come back tomorrow.</p>
    }
    else
    {
        <div class="application-card">
            <div class="card-header"><h2>@current.Title</h2>
                @if (current.Summary is not null) { <p>@current.Summary</p> }
            </div>
            <div class="card-body">
                @if (!revealed)
                {
                    @if (current.RequireRecall)
                    {
                        <textarea rows="5" @bind="attempt" placeholder="Write what you remember…"></textarea>
                    }
                    <button class="action-btn" @onclick="() => revealed = true">Reveal</button>
                }
                else
                {
                    @if (current.RequireRecall && !string.IsNullOrWhiteSpace(attempt))
                    {
                        <div class="content-grid">
                            <div><h3>Your attempt</h3><p style="white-space:pre-wrap">@attempt</p></div>
                            <div><h3>Answer</h3><div class="rich-content">@((MarkupString)current.Description)</div></div>
                        </div>
                    }
                    else
                    {
                        <div class="rich-content">@((MarkupString)current.Description)</div>
                    }
                    <div class="card-actions">
                        <span>How well did you recall this?</span>
                        @for (var q = 1; q <= 5; q++)
                        {
                            var quality = q;
                            <button class="action-btn" @onclick="() => RateAsync(quality)">@quality</button>
                        }
                    </div>
                }
            </div>
        </div>
        <p>@(queue.Count) remaining</p>
    }
</div>

@code {
    private ReviewDashboard? dashboard;
    private Queue<Note> queue = new();
    private Note? current;
    private bool revealed;
    private string attempt = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        dashboard = await ReviewService.GetDashboardAsync();
        queue = new Queue<Note>(await ReviewService.GetDueAsync());
        Advance();
    }

    private void Advance()
    {
        revealed = false;
        attempt = string.Empty;
        current = queue.Count > 0 ? queue.Dequeue() : null;
    }

    private async Task RateAsync(int quality)
    {
        await ReviewService.RecordReviewAsync(current!.Id, quality);
        dashboard = await ReviewService.GetDashboardAsync();
        Advance();
    }
}
```

Adjust class names to whatever the existing `NotesReview.razor` actually uses (keep its look); add `stat-card` / `confidence-table` styles to `app.css` only if no equivalent exists — then bump `app.css?v=` in `App.razor:16`.

- [ ] **Step 2: Verify** — create 2-3 notes, open `/notes/review`: all appear (never reviewed = due). Rate one 5 → disappears; rate one 1 → record resets. Refresh: dashboard counts update. Confidence trend appears per category after a few ratings.

- [ ] **Step 3: Commit**

```bash
git add -A && git commit -m "feat: due-driven review page with SM-2 rating + confidence dashboard"
```

---

### Task 9: Article entity, ArticlesService, ConceptDraft carrier

**Files:**
- Create: `JobApplicationManager/Models/LearningHub/Article.cs`
- Create: `JobApplicationManager/Services/IArticlesService.cs`
- Create: `JobApplicationManager/Services/ArticlesService.cs`
- Create: `JobApplicationManager/Services/ConceptDraftService.cs`
- Modify: `JobApplicationManager/Data/ApplicationDbContext.cs`
- Modify: `JobApplicationManager/Startup.cs`

**Interfaces:**
- Produces (used by Tasks 10–13):

```csharp
public enum ArticleStatus { New, Saved, Dismissed, Promoted }
public interface IArticlesService
{
    Task<List<Article>> GetDigestAsync(bool includeDismissed = false);
    Task<Article?> GetAsync(Guid id);
    Task<bool> ExistsByUrlAsync(string url);
    Task AddAsync(Article article);                    // used by feed ingestion
    Task SetStatusAsync(Guid id, ArticleStatus status);
}
// ConceptDraftService (scoped, in-memory): string? Title, Summary, BodyHtml; bool HasDraft; void Set(...); void Clear();
```

- [ ] **Step 1: Entity**

```csharp
// Models/LearningHub/Article.cs
using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models.LearningHub
{
    public enum ArticleStatus { New, Saved, Dismissed, Promoted }

    // ponytail: digest articles are app-global (personal install); add UserId if a second user ever cares
    public class Article
    {
        public Guid Id { get; set; }
        [Required, MaxLength(300)]
        public string Title { get; set; } = string.Empty;
        [Required, MaxLength(2000)]
        public string Url { get; set; } = string.Empty;
        [MaxLength(100)]
        public string SourceName { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;      // AI summary (plain text)
        [MaxLength(150)]
        public string? AutoCategory { get; set; }                 // keyword-matched, Task 12
        public DateTime PublishedDate { get; set; }
        public DateTime FetchedDate { get; set; } = DateTime.UtcNow;
        public ArticleStatus Status { get; set; } = ArticleStatus.New;
    }
}
```

DbContext: `public DbSet<Article> Articles => Set<Article>();` plus:

```csharp
builder.Entity<Article>(e =>
{
    e.HasIndex(x => x.Url).IsUnique();   // dedupe key for feed polling
    e.HasIndex(x => x.Status);
});
```

```bash
dotnet ef migrations add AddArticles --project JobApplicationManager
```

- [ ] **Step 2: ArticlesService**

```csharp
// Services/IArticlesService.cs
using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public interface IArticlesService
    {
        Task<List<Article>> GetDigestAsync(bool includeDismissed = false);
        Task<Article?> GetAsync(Guid id);
        Task<bool> ExistsByUrlAsync(string url);
        Task AddAsync(Article article);
        Task SetStatusAsync(Guid id, ArticleStatus status);
    }
}
```

```csharp
// Services/ArticlesService.cs
using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using Microsoft.EntityFrameworkCore;

namespace JobApplicationManager.Services
{
    public class ArticlesService : IArticlesService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        public ArticlesService(IDbContextFactory<ApplicationDbContext> factory) => _factory = factory;

        public async Task<List<Article>> GetDigestAsync(bool includeDismissed = false)
        {
            await using var db = await _factory.CreateDbContextAsync();
            var q = db.Articles.AsNoTracking();
            if (!includeDismissed) q = q.Where(a => a.Status != ArticleStatus.Dismissed);
            return await q.OrderByDescending(a => a.PublishedDate).Take(200).ToListAsync();
        }

        public async Task<Article?> GetAsync(Guid id)
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.Articles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        }

        public async Task<bool> ExistsByUrlAsync(string url)
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.Articles.AnyAsync(a => a.Url == url);
        }

        public async Task AddAsync(Article article)
        {
            await using var db = await _factory.CreateDbContextAsync();
            db.Articles.Add(article);
            await db.SaveChangesAsync();
        }

        public async Task SetStatusAsync(Guid id, ArticleStatus status)
        {
            await using var db = await _factory.CreateDbContextAsync();
            var article = await db.Articles.FirstOrDefaultAsync(a => a.Id == id);
            if (article is null) return;
            article.Status = status;
            await db.SaveChangesAsync();
        }
    }
}
```

- [ ] **Step 3: ConceptDraftService — the single bridge between article pipeline and concept system**

```csharp
// Services/ConceptDraftService.cs
namespace JobApplicationManager.Services
{
    // Scoped carrier for "Promote to Concept" / "Save as Concept": set draft, navigate to /notes?draft=1,
    // NoteDashboard consumes and clears it. Circuit-scoped state — intentionally not persisted.
    public class ConceptDraftService
    {
        public string? Title { get; private set; }
        public string? Summary { get; private set; }
        public string? BodyHtml { get; private set; }
        public bool HasDraft => Title is not null;

        public void Set(string title, string? summary, string? bodyHtml)
        {
            Title = title;
            Summary = summary;
            BodyHtml = bodyHtml;
        }

        public void Clear() { Title = null; Summary = null; BodyHtml = null; }
    }
}
```

- [ ] **Step 4: Register all three in `Startup.cs`**

```csharp
services.AddScoped<IArticlesService, ArticlesService>();
services.AddScoped<ConceptDraftService>();
```

- [ ] **Step 5: Build — expect success. Commit.**

```bash
git add -A && git commit -m "feat: Article entity + digest service + ConceptDraft bridge"
```

---

### Task 10: NoteDashboard draft prefill (Promote-to-Concept receiving end)

**Files:**
- Modify: `JobApplicationManager/Components/Pages/NoteDashboard.razor`

**Interfaces:**
- Consumes: `ConceptDraftService` (Task 9), `RichTextEditor.SetHtmlAsync` (Task 5)
- Produces: the `/notes?draft=1` contract used by Tasks 11, 13, 14.

- [ ] **Step 1: Handle `?draft=1`**

`NoteDashboard.razor` already handles `/notes?newForApp={id}` — find that query-param handling and add the same pattern for `draft`:

```csharp
[SupplyParameterFromQuery] public int? Draft { get; set; }  // match how newForApp is declared in the file
@inject ConceptDraftService ConceptDraft
```

In the same lifecycle spot where `newForApp` opens the create modal:

```csharp
if (Draft == 1 && ConceptDraft.HasDraft)
{
    newNote.Title = ConceptDraft.Title!;
    newNote.Summary = ConceptDraft.Summary;
    pendingDraftBody = ConceptDraft.BodyHtml;   // editor doesn't exist until modal renders
    ConceptDraft.Clear();
    OpenCreateModal();                          // match the file's actual method name
}
```

Body injection after the modal's editor initializes (in `OnAfterRenderAsync`, mirroring how `RichTextEditor` init is already sequenced):

```csharp
if (pendingDraftBody is not null && editorRef is not null)
{
    await editorRef.SetHtmlAsync(pendingDraftBody);
    newNote.IsAiGenerated = true;   // promoted summaries/answers are AI text
    pendingDraftBody = null;
}
```

- [ ] **Step 2: Verify** — temporarily set a draft from another page (or the debugger), navigate to `/notes?draft=1`: modal opens prefilled. Save works through the normal flow.

- [ ] **Step 3: Commit**

```bash
git add -A && git commit -m "feat: /notes?draft=1 prefill — receiving end of Promote to Concept"
```

---

### Task 11: Manual article ingestion page

**Files:**
- Create: `JobApplicationManager/Components/Pages/ArticleImport.razor`
- Modify: `JobApplicationManager/JobApplicationManager.csproj` (add SmartReader)
- Modify: `JobApplicationManager/Startup.cs` (named HttpClient for fetching)
- Modify: `JobApplicationManager/Components/Layout/NavMenu.razor`

**Interfaces:**
- Consumes: `IContentAssistant.SummarizeArticleAsync` (Task 3), `IAiSettingsService` (Task 1), `ConceptDraftService` + `/notes?draft=1` (Tasks 9-10)

- [ ] **Step 1: Add SmartReader**

```bash
dotnet add JobApplicationManager package SmartReader
```

(SmartReader is the .NET port of Mozilla Readability — exactly the "readability-style extraction" the spec names; HtmlSanitizer alone can't isolate main content.)

- [ ] **Step 2: Create the page**

```razor
@page "/articles/import"
@rendermode InteractiveServer
@attribute [Authorize]
@using JobApplicationManager.Models.LearningHub
@using JobApplicationManager.Services
@inject IContentAssistant Assistant
@inject IAiSettingsService AiSettingsService
@inject ConceptDraftService ConceptDraft
@inject NavigationManager Nav
@inject ToastService Toast

<PageTitle>Import Article</PageTitle>

<div class="form-container">
    <div class="form-wrapper">
        <h1>Import Article</h1>

        <div class="form-group">
            <label>Article URL</label>
            <input @bind="url" placeholder="https://…" />
            <button class="action-btn" disabled="@busy" @onclick="FetchUrlAsync">Fetch</button>
        </div>
        <div class="form-group">
            <label>…or paste raw text</label>
            <textarea rows="8" @bind="rawText"></textarea>
        </div>

        @if (Assistant.IsConfigured)
        {
            <button class="action-btn" disabled="@(busy || string.IsNullOrWhiteSpace(rawText))"
                    @onclick="SummarizeAsync">@(busy ? "Working…" : "Summarize")</button>
        }
        else { <p>Configure a Gemini API key to enable summarization.</p> }

        @if (summary is not null)
        {
            <div class="form-group">
                <label>Title</label>
                <input @bind="title" />
                <label>Summary (editable)</label>
                <textarea rows="6" @bind="summary"></textarea>
            </div>
            <button class="action-btn" @onclick="Promote">Promote to Concept</button>
        }
    </div>
</div>

@code {
    private string url = string.Empty;
    private string rawText = string.Empty;
    private string title = string.Empty;
    private string? summary;
    private bool busy;

    private async Task FetchUrlAsync()
    {
        busy = true;
        try
        {
            var reader = new SmartReader.Reader(url);
            var article = await reader.GetArticleAsync();
            if (!article.IsReadable) { Toast.ShowError("Could not extract readable content."); return; }
            title = article.Title ?? string.Empty;
            rawText = article.TextContent;
            Toast.ShowSuccess($"Extracted {article.TextContent.Length} characters");
        }
        catch (Exception ex) { Toast.ShowError($"Fetch failed: {ex.Message}"); }
        finally { busy = false; }
    }

    private async Task SummarizeAsync()
    {
        busy = true;
        try
        {
            var settings = await AiSettingsService.GetAsync();
            summary = await Assistant.SummarizeArticleAsync(rawText, settings);
            if (string.IsNullOrWhiteSpace(title)) title = "Untitled article";
        }
        catch (Exception ex) { Toast.ShowError($"Summarization failed: {ex.Message}"); }
        finally { busy = false; }
    }

    private void Promote()
    {
        ConceptDraft.Set(title, summary, bodyHtml: null); // body left for Generate Body or manual writing
        Nav.NavigateTo("/notes?draft=1");
    }
}
```

Nothing persists here — page state only, until Promote hands off to the normal note-creation flow. Cap `rawText` passed to the summarizer at ~40k chars (`rawText[..Math.Min(rawText.Length, 40_000)]`) to bound token cost.

- [ ] **Step 3: Nav link** — add "Import" NavLink to `NavMenu.razor` (same pattern as Task 4), or group under a "Reading" section with Task 13's Digest link.

- [ ] **Step 4: Verify** — run the app, fetch a real blog URL (e.g. a dev.to post): title + text extracted; Summarize produces editable summary; Promote opens the prefilled note modal; save creates the concept.

- [ ] **Step 5: Commit**

```bash
git add -A && git commit -m "feat: manual article import — URL/text → readability extract → summarize → promote"
```

---

### Task 12: Feed ingestion background service + auto-tagging (TDD on tagger)

**Files:**
- Create: `JobApplicationManager/Services/TagMatcher.cs`
- Create: `JobApplicationManager/Services/FeedIngestionService.cs`
- Modify: `JobApplicationManager/JobApplicationManager.csproj` (add System.ServiceModel.Syndication)
- Modify: `JobApplicationManager/appsettings.json` (feed list)
- Modify: `JobApplicationManager/Startup.cs`
- Test: `JobApplicationManager.Tests/TagMatcherTests.cs`

**Interfaces:**
- Consumes: `IArticlesService.ExistsByUrlAsync/AddAsync` (Task 9), `IContentAssistant.SummarizeArticleAsync` (Task 3)
- Produces: `static string? TagMatcher.Match(string text)` returning a category name or null; `FeedSource` config record; hosted `FeedIngestionService`.

- [ ] **Step 1: Failing TagMatcher tests**

```csharp
// JobApplicationManager.Tests/TagMatcherTests.cs
using JobApplicationManager.Services;
using Xunit;

public class TagMatcherTests
{
    [Theory]
    [InlineData("Async streams in C# 13 and .NET performance", "C#")]
    [InlineData("React 19 server components explained", "React")]
    [InlineData("Python type hints deep dive with mypy", "Python")]
    [InlineData("Understanding CAP theorem and distributed consensus", "Software Architecture")]
    [InlineData("Big-O of hash tables vs binary search trees", "CS Fundamentals")]
    public void Match_maps_keywords_to_category(string text, string expected)
        => Assert.Equal(expected, TagMatcher.Match(text));

    [Fact]
    public void Match_returns_null_when_nothing_matches()
        => Assert.Null(TagMatcher.Match("Top 10 productivity keyboards of 2026"));

    [Fact]
    public void Match_picks_category_with_most_hits()
        => Assert.Equal("React", TagMatcher.Match("Using react hooks, JSX and useEffect with a tiny bit of python"));
}
```

- [ ] **Step 2: Run — expect FAIL. Then implement:**

```csharp
// Services/TagMatcher.cs
namespace JobApplicationManager.Services
{
    // Keyword auto-tagging for digest articles. Matches against the spec's tracked categories.
    public static class TagMatcher
    {
        private static readonly Dictionary<string, string[]> Keywords = new()
        {
            ["C#"] = new[] { "c#", "csharp", ".net", "dotnet", "asp.net", "blazor", "entity framework", "nuget" },
            ["React"] = new[] { "react", "jsx", "hooks", "useeffect", "usestate", "next.js", "redux" },
            ["Python"] = new[] { "python", "django", "flask", "pandas", "mypy", "pip", "asyncio" },
            ["Software Architecture"] = new[] { "architecture", "microservice", "distributed", "cap theorem", "event sourcing", "cqrs", "domain-driven", "scalability", "consensus" },
            ["CS Fundamentals"] = new[] { "algorithm", "data structure", "big-o", "complexity", "hash table", "binary search", "linked list", "recursion", "graph theory" },
        };

        public static string? Match(string text)
        {
            var lower = text.ToLowerInvariant();
            var best = Keywords
                .Select(kv => (Category: kv.Key, Hits: kv.Value.Count(k => lower.Contains(k))))
                .Where(x => x.Hits > 0)
                .OrderByDescending(x => x.Hits)
                .FirstOrDefault();
            return best.Category;
        }
    }
}
```

Run: `dotnet test JobApplicationManager.Tests --filter TagMatcherTests` — expect PASS.

- [ ] **Step 3: Feed config in appsettings.json**

```json
"Feeds": {
  "PollHours": 6,
  "MaxItemsPerSourcePerPoll": 10,
  "Sources": [
    { "Name": "Hacker News", "Url": "https://news.ycombinator.com/rss" },
    { "Name": "dev.to C#", "Url": "https://dev.to/feed/tag/csharp" },
    { "Name": "dev.to React", "Url": "https://dev.to/feed/tag/react" },
    { "Name": "dev.to Python", "Url": "https://dev.to/feed/tag/python" },
    { "Name": "r/programming", "Url": "https://www.reddit.com/r/programming/.rss" },
    { "Name": "r/csharp", "Url": "https://www.reddit.com/r/csharp/.rss" },
    { "Name": "r/reactjs", "Url": "https://www.reddit.com/r/reactjs/.rss" },
    { "Name": ".NET Blog", "Url": "https://devblogs.microsoft.com/dotnet/feed/" },
    { "Name": "Real Python", "Url": "https://realpython.com/atom.xml" },
    { "Name": "Martin Fowler", "Url": "https://martinfowler.com/feed.atom" },
    { "Name": "InfoQ", "Url": "https://feed.infoq.com/" }
  ]
}
```

(react.dev has no official RSS feed at time of writing — verify; if absent, note it and skip. Newsletter web archives can be appended here later if they expose RSS.)

- [ ] **Step 4: Add syndication package + the background service**

```bash
dotnet add JobApplicationManager package System.ServiceModel.Syndication
```

```csharp
// Services/FeedIngestionService.cs
using System.ServiceModel.Syndication;
using System.Xml;
using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public record FeedSource(string Name, string Url);

    // First hosted service in the app. Singleton by nature — resolves scoped services per poll via scope factory.
    public class FeedIngestionService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpFactory;
        private readonly ILogger<FeedIngestionService> _logger;

        public FeedIngestionService(IServiceScopeFactory scopeFactory, IConfiguration config,
            IHttpClientFactory httpFactory, ILogger<FeedIngestionService> logger)
        {
            _scopeFactory = scopeFactory;
            _config = config;
            _httpFactory = httpFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var hours = _config.GetValue("Feeds:PollHours", 6);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(hours));
            do
            {
                try { await PollAllAsync(stoppingToken); }
                catch (Exception ex) { _logger.LogError(ex, "Feed poll failed"); }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        private async Task PollAllAsync(CancellationToken ct)
        {
            var sources = _config.GetSection("Feeds:Sources").Get<List<FeedSource>>() ?? new();
            var maxItems = _config.GetValue("Feeds:MaxItemsPerSourcePerPoll", 10);

            using var scope = _scopeFactory.CreateScope();
            var articles = scope.ServiceProvider.GetRequiredService<IArticlesService>();
            var assistant = scope.ServiceProvider.GetRequiredService<IContentAssistant>();
            var http = _httpFactory.CreateClient("feeds");

            // ponytail: summaries use default AiSettings, not per-user — background job has no user context
            var settings = new AiSettings();

            foreach (var source in sources)
            {
                try
                {
                    using var stream = await http.GetStreamAsync(source.Url, ct);
                    using var xml = XmlReader.Create(stream);
                    var feed = SyndicationFeed.Load(xml);

                    foreach (var item in feed.Items.Take(maxItems))
                    {
                        var url = item.Links.FirstOrDefault()?.Uri.ToString();
                        if (url is null || await articles.ExistsByUrlAsync(url)) continue;

                        var title = item.Title?.Text ?? "(untitled)";
                        var content = HtmlText.ToPlainText(
                            (item.Content as TextSyndicationContent)?.Text ?? item.Summary?.Text ?? string.Empty);

                        var summary = content;
                        if (assistant.IsConfigured && content.Length > 200)
                        {
                            try { summary = await assistant.SummarizeArticleAsync(content, settings, ct); }
                            catch (Exception ex) { _logger.LogWarning(ex, "Summarize failed for {Url}", url); }
                        }

                        await articles.AddAsync(new Article
                        {
                            Id = Guid.NewGuid(),
                            Title = title.Length > 300 ? title[..300] : title,
                            Url = url,
                            SourceName = source.Name,
                            Summary = summary,
                            AutoCategory = TagMatcher.Match($"{title} {content}"),
                            PublishedDate = item.PublishDate.UtcDateTime == default
                                ? DateTime.UtcNow : item.PublishDate.UtcDateTime,
                        });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Feed {Name} failed, continuing", source.Name);
                }
            }
        }
    }
}
```

Register in `Startup.cs`:

```csharp
services.AddHttpClient("feeds", c =>
    c.DefaultRequestHeaders.UserAgent.ParseAdd("LearningHub/1.0 (personal RSS reader)"));  // Reddit rejects blank UAs
services.AddHostedService<FeedIngestionService>();
```

**Gotcha:** `SummarizeArticleAsync` on every new item costs one Gemini call each — `MaxItemsPerSourcePerPoll` bounds it (~110 calls worst case first run; flash-lite is cheap). If that's still too chatty, set the value lower in config.

- [ ] **Step 5: Verify** — run the app; check logs for one poll cycle completing; confirm `Articles` table rows appear (e.g. `sqlite3 jobapps.db "select SourceName, Title from Articles limit 10"` or via the digest page from Task 13). One failing feed must not stop the others (see per-source try/catch).

- [ ] **Step 6: Commit**

```bash
git add -A && git commit -m "feat: RSS feed ingestion background service + keyword auto-tagging"
```

---

### Task 13: Digest view

**Files:**
- Create: `JobApplicationManager/Components/Pages/Digest.razor`
- Modify: `JobApplicationManager/Components/Layout/NavMenu.razor`

**Interfaces:**
- Consumes: `IArticlesService` (Task 9), `ConceptDraftService` + `/notes?draft=1` (Tasks 9-10)

- [ ] **Step 1: Create the page**

```razor
@page "/digest"
@rendermode InteractiveServer
@attribute [Authorize]
@using JobApplicationManager.Models.LearningHub
@using JobApplicationManager.Services
@inject IArticlesService Articles
@inject ConceptDraftService ConceptDraft
@inject NavigationManager Nav

<PageTitle>Digest</PageTitle>

<div class="applications-container">
    <div class="page-header"><h1>Reading Digest</h1></div>
    <div class="controls-bar">
        <select @bind="categoryFilter" @bind:after="StateHasChanged">
            <option value="">All categories</option>
            @foreach (var c in articles.Select(a => a.AutoCategory).Where(c => c != null).Distinct())
            { <option value="@c">@c</option> }
        </select>
    </div>

    <div class="applications-grid">
        @foreach (var a in Filtered)
        {
            <div class="application-card">
                <div class="card-header">
                    <a href="@a.Url" target="_blank" rel="noopener">@a.Title</a>
                    <span class="tag-chip">@a.SourceName</span>
                    @if (a.AutoCategory is not null) { <span class="tag-chip">@a.AutoCategory</span> }
                    @if (a.Status == ArticleStatus.Saved) { <span class="tag-chip">saved</span> }
                </div>
                <div class="card-body"><p>@a.Summary</p></div>
                <div class="card-actions">
                    <button class="action-btn" @onclick="() => PromoteAsync(a)">Promote to Concept</button>
                    <button class="action-btn" @onclick="() => SetStatusAsync(a, ArticleStatus.Saved)">Save</button>
                    <button class="action-btn" @onclick="() => SetStatusAsync(a, ArticleStatus.Dismissed)">Dismiss</button>
                </div>
            </div>
        }
    </div>
    @if (!Filtered.Any()) { <p>No articles yet — the feed poller runs every few hours.</p> }
</div>

@code {
    private List<Article> articles = new();
    private string categoryFilter = string.Empty;

    private IEnumerable<Article> Filtered => string.IsNullOrEmpty(categoryFilter)
        ? articles : articles.Where(a => a.AutoCategory == categoryFilter);

    protected override async Task OnInitializedAsync() => articles = await Articles.GetDigestAsync();

    private async Task SetStatusAsync(Article a, ArticleStatus status)
    {
        await Articles.SetStatusAsync(a.Id, status);
        articles = await Articles.GetDigestAsync();
    }

    private async Task PromoteAsync(Article a)
    {
        await Articles.SetStatusAsync(a.Id, ArticleStatus.Promoted);
        ConceptDraft.Set(a.Title, a.Summary, bodyHtml: null);
        Nav.NavigateTo("/notes?draft=1");
    }
}
```

- [ ] **Step 2: Nav link** — add "Digest" to `NavMenu.razor` next to the Import link.

- [ ] **Step 3: Verify** — with rows from Task 12: list renders, category filter works, Dismiss hides on reload, Promote opens the prefilled create-note modal and marks the article Promoted.

- [ ] **Step 4: Commit**

```bash
git add -A && git commit -m "feat: digest view — promote/save/dismiss feed articles"
```

---

### Task 14: Quick Ask panel

**Files:**
- Create: `JobApplicationManager/Components/Shared/QuickAskPanel.razor`
- Modify: `JobApplicationManager/Components/Layout/MainLayout.razor`
- Modify: `JobApplicationManager/wwwroot/app.css` (+ bump version in `App.razor:16`)

**Interfaces:**
- Consumes: `IContentAssistant.AnswerQuickQuestionAsync` (Task 3), `IAiSettingsService` (Task 1), `ConceptDraftService` + `/notes?draft=1` (Tasks 9-10)

- [ ] **Step 1: Create the component**

```razor
@* Components/Shared/QuickAskPanel.razor — session-only Q&A; nothing persisted unless Saved as Concept *@
@using JobApplicationManager.Models.LearningHub
@using JobApplicationManager.Services
@inject IContentAssistant Assistant
@inject IAiSettingsService AiSettingsService
@inject ConceptDraftService ConceptDraft
@inject NavigationManager Nav

@if (Assistant.IsConfigured)
{
    <button class="quick-ask-fab" @onclick="() => open = !open" title="Quick AI ask">✨</button>

    @if (open)
    {
        <div class="quick-ask-panel">
            <div class="quick-ask-header">
                <strong>Quick Ask</strong>
                <span class="quick-ask-hint">session only — not saved</span>
                <button @onclick="() => open = false">✕</button>
            </div>
            <div class="quick-ask-history">
                @foreach (var (q, a) in history)
                {
                    <div class="quick-ask-q">@q</div>
                    <div class="quick-ask-a rich-content">@((MarkupString)a)</div>
                    <button class="action-btn" @onclick="() => SaveAsConcept(q, a)">Save as Concept</button>
                }
                @if (busy) { <div class="quick-ask-a">Thinking…</div> }
            </div>
            <div class="quick-ask-input">
                <input @bind="question" @bind:event="oninput"
                       @onkeyup="@(e => { if (e.Key == "Enter") _ = AskAsync(); })"
                       placeholder="e.g. syntax for C# pattern matching" />
                <button class="action-btn" disabled="@(busy || string.IsNullOrWhiteSpace(question))"
                        @onclick="AskAsync">Ask</button>
            </div>
        </div>
    }
}

@code {
    private bool open;
    private bool busy;
    private string question = string.Empty;
    private readonly List<(string Question, string Answer)> history = new(); // circuit-scoped: cleared on refresh

    private async Task AskAsync()
    {
        var q = question.Trim();
        if (q.Length == 0) return;
        question = string.Empty;
        busy = true;
        try
        {
            var settings = await AiSettingsService.GetAsync();
            var answer = await Assistant.AnswerQuickQuestionAsync(q, settings);
            history.Add((q, answer));
        }
        catch (Exception ex) { history.Add((q, $"<p>Error: {ex.Message}</p>")); }
        finally { busy = false; }
    }

    private void SaveAsConcept(string q, string answerHtml)
    {
        ConceptDraft.Set(title: q, summary: null, bodyHtml: answerHtml);
        Nav.NavigateTo("/notes?draft=1");
    }
}
```

- [ ] **Step 2: Mount in MainLayout.razor** — add `<QuickAskPanel />` next to where `<ToastHost />` is rendered (read the layout to find it).

- [ ] **Step 3: CSS** — add to `app.css` using existing vars (`--surface`, `--primary`, `--gray-*`): `.quick-ask-fab` (fixed bottom-right round button), `.quick-ask-panel` (fixed bottom-right card, `background: var(--surface)`, max-height 70vh, `overflow-y: auto` history), `.quick-ask-q` (bold), `.quick-ask-a` (indented). Bump `app.css?v=` in `App.razor:16`.

- [ ] **Step 4: Verify** — ask a question on any page: answer renders; refresh clears history; Save as Concept opens the prefilled note modal with the answer as body (provenance flag set by Task 10's prefill code).

- [ ] **Step 5: Commit**

```bash
git add -A && git commit -m "feat: quick-ask AI panel with save-as-concept"
```

---

### Task 15: Final verification sweep

- [ ] **Step 1: Full test run** — `dotnet test JobApplicationManager.Tests`: all green (new: PromptBuilder, GeminiPayload, Sm2, TagMatcher; existing: NotesWikiLink, Momentum, JobImportParser, BusinessCard).
- [ ] **Step 2: End-to-end walk** — run the app and exercise: create concept with Generate Body → active recall on details → review flow rates + reschedules → import a URL manually → promote → digest shows feed articles → promote one → quick ask → save as concept. Check delete of a concept with a ReviewRecord and links still works.
- [ ] **Step 3: Regression check** — job applications, documents, existing notes list/graph/PDF export unaffected.
- [ ] **Step 4: Commit any fixes; done.**

---

## Stretch goals (not planned — implement only after Tasks 1-15 are solid)

- **AI-suggested related concepts:** add `SuggestRelatedAsync(title, existingTitles)` to `IContentAssistant`; graph view already exists (`NotesGraph.razor`).
- **"Ask your notes":** prompt = question + concatenated owned concept titles/summaries; needs prompt-size budgeting.
- **Interview outcome log:** new entity linking `JobApplication` ↔ reviewed concepts.
- **Trend surfacing:** GROUP BY keyword over recent `Articles` — pure SQL/LINQ, no AI.
- **Anki/markdown export:** follow `INotesPdfService` pattern; Anki TSV import format is trivial (front/back tab-separated).
- **Newsletter email/IMAP polling:** only if a wanted newsletter has no web archive/RSS.

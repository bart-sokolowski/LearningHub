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

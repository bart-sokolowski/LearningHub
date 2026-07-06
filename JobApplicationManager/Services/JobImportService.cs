using System.Text.RegularExpressions;

namespace JobApplicationManager.Services
{
    public record ParsedJob(string? Title, string? Company, string? Location, string? Salary,
        string? Url, string? DescriptionText);

    public interface IJobImportService
    {
        /// <summary>Accepts a pasted job description OR a posting URL and returns
        /// best-effort parsed fields to pre-fill the application form.</summary>
        Task<ParsedJob> ImportAsync(string input);
    }

    public class JobImportService : IJobImportService
    {
        private readonly HttpClient _http;

        public JobImportService(HttpClient http)
        {
            _http = http;
            _http.Timeout = TimeSpan.FromSeconds(10);
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (JobTracker)");
        }

        public async Task<ParsedJob> ImportAsync(string input)
        {
            input = (input ?? "").Trim();
            if (Uri.TryCreate(input, UriKind.Absolute, out var uri)
                && (uri.Scheme == "http" || uri.Scheme == "https"))
            {
                string html;
                try
                {
                    html = await _http.GetStringAsync(uri);
                }
                catch
                {
                    // Site blocked us or is down — return just the URL, user pastes text instead
                    return new ParsedJob(null, null, null, null, input, null);
                }

                var ogTitle = MetaContent(html, "og:title") ?? TagContent(html, "title");
                var ogSite = MetaContent(html, "og:site_name");
                var text = HtmlText.ToPlainText(html);
                var parsed = ParseText(text);

                // og:title is usually "Job Title - Company | Site" — prefer its first segment
                var (titleFromOg, companyFromOg) = SplitOgTitle(ogTitle);
                return new ParsedJob(
                    titleFromOg ?? parsed.Title,
                    ogSite ?? companyFromOg ?? parsed.Company,
                    parsed.Location,
                    parsed.Salary,
                    input,
                    text.Length > 100 ? text : null);
            }

            var fromText = ParseText(input);
            return fromText with { DescriptionText = input };
        }

        // ── Heuristics (pure, testable) ──

        private static readonly Regex SalaryRegex = new(
            @"(?:[£$€]|PLN|GBP|USD|EUR)\s?\d[\d,. ]*\s?k?(?:\s?[-–—]\s?(?:[£$€]|PLN|GBP|USD|EUR)?\s?\d[\d,. ]*\s?k?)?(?:\s?(?:per|/)\s?(?:year|annum|month|hour|yr|mo|hr))?",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex CompanyAtRegex = new(
            @"\bat\s+([A-Z][A-Za-z0-9&.,'\- ]{2,40})", RegexOptions.Compiled);

        public static ParsedJob ParseText(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new ParsedJob(null, null, null, null, null, null);

            var lines = text.Split('\n')
                .Select(l => l.Trim())
                .Where(l => l.Length > 0)
                .ToList();

            string? title = LabeledValue(lines, "job title", "title", "position", "role")
                ?? (lines.Count > 0 && lines[0].Length <= 90 ? lines[0] : null);

            string? company = LabeledValue(lines, "company", "employer");
            if (company == null)
            {
                var m = lines.Take(6).Select(l => CompanyAtRegex.Match(l)).FirstOrDefault(m => m.Success);
                if (m != null) company = m.Groups[1].Value.Trim().TrimEnd('.', ',');
            }

            string? location = LabeledValue(lines, "location", "based in", "workplace");
            if (location == null)
            {
                var remote = lines.Take(12).FirstOrDefault(l =>
                    l.Length <= 60 && Regex.IsMatch(l, @"\b(remote|hybrid|on-?site)\b", RegexOptions.IgnoreCase));
                location = remote;
            }

            var salary = SalaryRegex.Match(text) is { Success: true } sm ? sm.Value.Trim() : null;

            return new ParsedJob(Truncate(title, 150), Truncate(company, 100),
                Truncate(location, 150), Truncate(salary, 60), null, null);
        }

        private static string? LabeledValue(List<string> lines, params string[] labels)
        {
            foreach (var line in lines.Take(30))
            {
                foreach (var label in labels)
                {
                    if (line.StartsWith(label + ":", StringComparison.OrdinalIgnoreCase))
                    {
                        var value = line[(label.Length + 1)..].Trim();
                        if (value.Length > 0) return value;
                    }
                }
            }
            return null;
        }

        private static (string? Title, string? Company) SplitOgTitle(string? ogTitle)
        {
            if (string.IsNullOrWhiteSpace(ogTitle)) return (null, null);
            var parts = ogTitle.Split(new[] { " - ", " – ", " | " }, StringSplitOptions.TrimEntries);
            return parts.Length >= 2 ? (parts[0], parts[1]) : (ogTitle.Trim(), null);
        }

        private static string? MetaContent(string html, string property)
        {
            var m = Regex.Match(html,
                $@"<meta[^>]+(?:property|name)\s*=\s*[""']{Regex.Escape(property)}[""'][^>]*content\s*=\s*[""']([^""']+)[""']",
                RegexOptions.IgnoreCase);
            if (!m.Success)
            {
                // content= can precede property=
                m = Regex.Match(html,
                    $@"<meta[^>]+content\s*=\s*[""']([^""']+)[""'][^>]*(?:property|name)\s*=\s*[""']{Regex.Escape(property)}[""']",
                    RegexOptions.IgnoreCase);
            }
            return m.Success ? System.Net.WebUtility.HtmlDecode(m.Groups[1].Value) : null;
        }

        private static string? TagContent(string html, string tag)
        {
            var m = Regex.Match(html, $@"<{tag}[^>]*>([^<]+)</{tag}>", RegexOptions.IgnoreCase);
            return m.Success ? System.Net.WebUtility.HtmlDecode(m.Groups[1].Value).Trim() : null;
        }

        private static string? Truncate(string? s, int max) =>
            s == null ? null : (s.Length <= max ? s : s[..max]);
    }
}

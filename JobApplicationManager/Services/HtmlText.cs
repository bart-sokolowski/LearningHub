using System.Net;
using System.Text.RegularExpressions;

namespace JobApplicationManager.Services
{
    /// <summary>Helpers for working with rich-text (HTML) note content.</summary>
    public static partial class HtmlText
    {
        [GeneratedRegex("<[^>]+>")]
        private static partial Regex TagRegex();

        [GeneratedRegex(@"\s+")]
        private static partial Regex WhitespaceRegex();

        /// <summary>Strips tags and decodes entities for plain-text contexts (cards, PDF, search).</summary>
        public static string ToPlainText(string? html)
        {
            if (string.IsNullOrWhiteSpace(html)) return "";
            var text = TagRegex().Replace(html, " ");
            text = WebUtility.HtmlDecode(text);
            return WhitespaceRegex().Replace(text, " ").Trim();
        }

        /// <summary>True when the HTML has no visible content (e.g. Quill's empty "&lt;p&gt;&lt;br&gt;&lt;/p&gt;").</summary>
        public static bool IsEmpty(string? html) => ToPlainText(html).Length == 0;

        public static string Excerpt(string? html, int maxLength = 180)
        {
            var text = ToPlainText(html);
            return text.Length <= maxLength ? text : text[..maxLength].Trim() + "...";
        }
    }
}

using System.Text;
using UglyToad.PdfPig;

namespace JobApplicationManager.Services
{
    public static class ResumeTextExtractor
    {
        /// <summary>Extracts plain text from a stored resume (PDF or TXT). Returns null when unsupported.</summary>
        public static string? Extract(string filePath, string contentType)
        {
            if (contentType == "application/pdf")
            {
                var sb = new StringBuilder();
                using var pdf = PdfDocument.Open(filePath);
                foreach (var page in pdf.GetPages())
                {
                    sb.AppendLine(page.Text);
                }
                return sb.ToString();
            }

            if (contentType == "text/plain")
            {
                return File.ReadAllText(filePath);
            }

            return null;
        }
    }
}

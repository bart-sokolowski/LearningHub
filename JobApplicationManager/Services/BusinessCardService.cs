using JobApplicationManager.Models;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace JobApplicationManager.Services
{
    public interface IBusinessCardService
    {
        /// <summary>The link the QR encodes: the public profile page when enabled,
        /// otherwise the best available personal link.</summary>
        string? PrimaryLink(ApplicationUser user, string? baseUrl);

        /// <summary>PNG QR code (base64, no data: prefix) pointing at the user's primary link.</summary>
        string? GenerateQrBase64(ApplicationUser user, string? baseUrl);

        /// <summary>Printable PDF business card (standard 85 x 55 mm, front side).</summary>
        byte[] GeneratePdf(ApplicationUser user, string? baseUrl);
    }

    public class BusinessCardService : IBusinessCardService
    {
        public string? PrimaryLink(ApplicationUser user, string? baseUrl)
        {
            // A live public profile is the best QR target — it shows a full
            // resume-style summary to anyone who scans, no login needed.
            if (user.IsPublicProfile && !string.IsNullOrEmpty(user.PublicSlug) && !string.IsNullOrEmpty(baseUrl))
                return $"{baseUrl.TrimEnd('/')}/u/{user.PublicSlug}";

            return user.LinkedInUrl ?? user.PortfolioUrl ?? user.GitHubUrl
                ?? (string.IsNullOrEmpty(user.Email) ? null : $"mailto:{user.Email}");
        }

        public string? GenerateQrBase64(ApplicationUser user, string? baseUrl)
        {
            var link = PrimaryLink(user, baseUrl);
            if (link == null) return null;

            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.Q);
            var png = new PngByteQRCode(data).GetGraphic(10);
            return Convert.ToBase64String(png);
        }

        public byte[] GeneratePdf(ApplicationUser user, string? baseUrl)
        {
            var qrBase64 = GenerateQrBase64(user, baseUrl);
            var qrBytes = qrBase64 == null ? null : Convert.FromBase64String(qrBase64);

            return Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(242, 156); // 85 x 55 mm in points
                    page.Margin(16);
                    page.PageColor("#2e2116");
                    page.DefaultTextStyle(x => x.FontColor(Colors.White).FontSize(9));

                    page.Content().Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            col.Item().Text(user.DisplayName ?? user.Email ?? "")
                                .FontSize(15).SemiBold().FontColor("#e6a95c");

                            if (!string.IsNullOrEmpty(user.Headline))
                                col.Item().PaddingTop(2).Text(user.Headline).FontSize(9.5f);

                            col.Item().PaddingTop(10);

                            if (!string.IsNullOrEmpty(user.Email))
                                col.Item().Text(user.Email!).FontSize(8).FontColor("#d8cbb8");
                            if (!string.IsNullOrEmpty(user.PhoneNumber))
                                col.Item().Text(user.PhoneNumber!).FontSize(8).FontColor("#d8cbb8");
                            if (!string.IsNullOrEmpty(user.Location))
                                col.Item().Text(user.Location!).FontSize(8).FontColor("#d8cbb8");
                            if (!string.IsNullOrEmpty(user.LinkedInUrl))
                                col.Item().PaddingTop(4).Text(user.LinkedInUrl!).FontSize(7).FontColor("#e0b25a");
                            if (!string.IsNullOrEmpty(user.GitHubUrl))
                                col.Item().Text(user.GitHubUrl!).FontSize(7).FontColor("#e0b25a");
                        });

                        if (qrBytes != null)
                        {
                            row.ConstantItem(64).AlignMiddle().Column(col =>
                            {
                                col.Item().Background(Colors.White).Padding(4).Image(qrBytes);
                            });
                        }
                    });
                });
            }).GeneratePdf();
        }
    }
}

using JobApplicationManager.Models;
using JobApplicationManager.Services;
using Xunit;

namespace JobApplicationManager.Tests
{
    public class BusinessCardServiceTests
    {
        [Fact]
        public void GenerateVCard_ContainsContactFields_AndPublicProfileUrl()
        {
            var svc = new BusinessCardService();
            var user = new ApplicationUser
            {
                DisplayName = "Jane Doe",
                Email = "jane@example.com",
                PhoneNumber = "+48 123 456 789",
                Headline = "Senior .NET Developer",
                Location = "Warsaw, Poland",
                LinkedInUrl = "https://linkedin.com/in/janedoe",
                IsPublicProfile = true,
                PublicSlug = "jane-doe"
            };

            var vcf = svc.GenerateVCard(user, "https://myapp.example");

            Assert.StartsWith("BEGIN:VCARD", vcf);
            Assert.EndsWith("END:VCARD", vcf);
            Assert.Contains("FN:Jane Doe", vcf);
            Assert.Contains("N:Doe;Jane;;;", vcf);
            Assert.Contains("TITLE:Senior .NET Developer", vcf);
            Assert.Contains("EMAIL;TYPE=INTERNET:jane@example.com", vcf);
            Assert.Contains("TEL;TYPE=CELL:+48 123 456 789", vcf);
            Assert.Contains("URL:https://myapp.example/u/jane-doe", vcf);
            Assert.Contains("URL:https://linkedin.com/in/janedoe", vcf);
        }

        [Fact]
        public void GenerateVCard_EscapesSpecialCharacters()
        {
            var svc = new BusinessCardService();
            var user = new ApplicationUser
            {
                DisplayName = "Bob Smith",
                Email = "bob@example.com",
                Headline = "Dev; Ops, Cloud"
            };

            var vcf = svc.GenerateVCard(user, null);

            Assert.Contains(@"TITLE:Dev\; Ops\, Cloud", vcf);
        }
    }
}

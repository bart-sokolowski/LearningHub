using JobApplicationManager.Services;
using Xunit;

namespace JobApplicationManager.Tests
{
    public class JobImportParserTests
    {
        [Fact]
        public void ParseText_TypicalPaste_FindsTitleCompanyLocationSalary()
        {
            var jd = """
                Senior .NET Developer
                Company: Acme Software Ltd
                Location: Warsaw / Hybrid
                Salary: £65,000 - £80,000 per year

                We are looking for an experienced developer...
                """;

            var parsed = JobImportService.ParseText(jd);

            Assert.Equal("Senior .NET Developer", parsed.Title);
            Assert.Equal("Acme Software Ltd", parsed.Company);
            Assert.Equal("Warsaw / Hybrid", parsed.Location);
            Assert.NotNull(parsed.Salary);
            Assert.Contains("65,000", parsed.Salary);
        }

        [Fact]
        public void ParseText_CompanyFromAtPattern_AndRemoteLine()
        {
            var jd = """
                Backend Engineer at Contoso
                Fully remote within the EU
                PLN 20 000 - 28 000 / month
                """;

            var parsed = JobImportService.ParseText(jd);

            Assert.Equal("Backend Engineer at Contoso", parsed.Title);
            Assert.Equal("Contoso", parsed.Company);
            Assert.Contains("remote", parsed.Location, StringComparison.OrdinalIgnoreCase);
            Assert.NotNull(parsed.Salary);
        }

        [Fact]
        public void ParseText_EmptyInput_ReturnsNulls()
        {
            var parsed = JobImportService.ParseText("   ");
            Assert.Null(parsed.Title);
            Assert.Null(parsed.Company);
        }
    }
}

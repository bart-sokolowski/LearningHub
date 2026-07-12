using System.Text.Json;
using JobApplicationManager.Services;
using Xunit;

namespace JobApplicationManager.Tests
{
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
}

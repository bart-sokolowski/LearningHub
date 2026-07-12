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

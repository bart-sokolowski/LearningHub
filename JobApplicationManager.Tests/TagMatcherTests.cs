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

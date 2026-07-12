namespace JobApplicationManager.Services
{
    // Keyword auto-tagging for digest articles. Matches against the spec's tracked categories.
    public static class TagMatcher
    {
        private static readonly Dictionary<string, string[]> Keywords = new()
        {
            ["C#"] = new[] { "c#", "csharp", ".net", "dotnet", "asp.net", "blazor", "entity framework", "nuget" },
            ["React"] = new[] { "react", "jsx", "hooks", "useeffect", "usestate", "next.js", "redux" },
            ["Python"] = new[] { "python", "django", "flask", "pandas", "mypy", "pip", "asyncio" },
            ["Software Architecture"] = new[] { "architecture", "microservice", "distributed", "cap theorem", "event sourcing", "cqrs", "domain-driven", "scalability", "consensus" },
            ["CS Fundamentals"] = new[] { "algorithm", "data structure", "big-o", "complexity", "hash table", "binary search", "linked list", "recursion", "graph theory" },
        };

        public static string? Match(string text)
        {
            var lower = text.ToLowerInvariant();
            var best = Keywords
                .Select(kv => (Category: kv.Key, Hits: kv.Value.Count(k => lower.Contains(k))))
                .Where(x => x.Hits > 0)
                .OrderByDescending(x => x.Hits)
                .FirstOrDefault();
            return best.Category;
        }
    }
}

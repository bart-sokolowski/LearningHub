using System.ServiceModel.Syndication;
using System.Xml;
using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public record FeedSource(string Name, string Url);

    // First hosted service in the app. Singleton by nature — resolves scoped services per poll via scope factory.
    public class FeedIngestionService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpFactory;
        private readonly ILogger<FeedIngestionService> _logger;

        public FeedIngestionService(IServiceScopeFactory scopeFactory, IConfiguration config,
            IHttpClientFactory httpFactory, ILogger<FeedIngestionService> logger)
        {
            _scopeFactory = scopeFactory;
            _config = config;
            _httpFactory = httpFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var hours = _config.GetValue("Feeds:PollHours", 6);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(hours));
            do
            {
                try { await PollAllAsync(stoppingToken); }
                catch (Exception ex) { _logger.LogError(ex, "Feed poll failed"); }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        private async Task PollAllAsync(CancellationToken ct)
        {
            var sources = _config.GetSection("Feeds:Sources").Get<List<FeedSource>>() ?? new();
            var maxItems = _config.GetValue("Feeds:MaxItemsPerSourcePerPoll", 10);

            using var scope = _scopeFactory.CreateScope();
            var articles = scope.ServiceProvider.GetRequiredService<IArticlesService>();
            var assistant = scope.ServiceProvider.GetRequiredService<IContentAssistant>();
            var http = _httpFactory.CreateClient("feeds");

            // ponytail: summaries use default AiSettings, not per-user — background job has no user context
            var settings = new AiSettings();

            foreach (var source in sources)
            {
                try
                {
                    using var stream = await http.GetStreamAsync(source.Url, ct);
                    using var xml = XmlReader.Create(stream);
                    var feed = SyndicationFeed.Load(xml);

                    foreach (var item in feed.Items.Take(maxItems))
                    {
                        var url = item.Links.FirstOrDefault()?.Uri.ToString();
                        if (url is null || await articles.ExistsByUrlAsync(url)) continue;

                        var title = item.Title?.Text ?? "(untitled)";
                        var content = HtmlText.ToPlainText(
                            (item.Content as TextSyndicationContent)?.Text ?? item.Summary?.Text ?? string.Empty);

                        var summary = content;
                        if (assistant.IsConfigured && content.Length > 200)
                        {
                            try { summary = await assistant.SummarizeArticleAsync(content, settings, ct); }
                            catch (Exception ex) { _logger.LogWarning(ex, "Summarize failed for {Url}", url); }
                        }

                        await articles.AddAsync(new Article
                        {
                            Id = Guid.NewGuid(),
                            Title = title.Length > 300 ? title[..300] : title,
                            Url = url,
                            SourceName = source.Name,
                            Summary = summary,
                            AutoCategory = TagMatcher.Match($"{title} {content}"),
                            PublishedDate = item.PublishDate.UtcDateTime == default
                                ? DateTime.UtcNow : item.PublishDate.UtcDateTime,
                        });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Feed {Name} failed, continuing", source.Name);
                }
            }
        }
    }
}

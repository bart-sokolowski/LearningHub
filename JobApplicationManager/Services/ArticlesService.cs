using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using Microsoft.EntityFrameworkCore;

namespace JobApplicationManager.Services
{
    public class ArticlesService : IArticlesService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        public ArticlesService(IDbContextFactory<ApplicationDbContext> factory) => _factory = factory;

        public async Task<List<Article>> GetDigestAsync(bool includeDismissed = false)
        {
            await using var db = await _factory.CreateDbContextAsync();
            var q = db.Articles.AsNoTracking();
            if (!includeDismissed) q = q.Where(a => a.Status != ArticleStatus.Dismissed);
            return await q.OrderByDescending(a => a.PublishedDate).Take(200).ToListAsync();
        }

        public async Task<Article?> GetAsync(Guid id)
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.Articles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        }

        public async Task<bool> ExistsByUrlAsync(string url)
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.Articles.AnyAsync(a => a.Url == url);
        }

        public async Task AddAsync(Article article)
        {
            await using var db = await _factory.CreateDbContextAsync();
            db.Articles.Add(article);
            await db.SaveChangesAsync();
        }

        public async Task SetStatusAsync(Guid id, ArticleStatus status)
        {
            await using var db = await _factory.CreateDbContextAsync();
            var article = await db.Articles.FirstOrDefaultAsync(a => a.Id == id);
            if (article is null) return;
            article.Status = status;
            await db.SaveChangesAsync();
        }
    }
}

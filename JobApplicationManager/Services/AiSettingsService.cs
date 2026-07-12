using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using Microsoft.EntityFrameworkCore;

namespace JobApplicationManager.Services
{
    public class AiSettingsService : IAiSettingsService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentUserService _currentUser;

        public AiSettingsService(IDbContextFactory<ApplicationDbContext> factory, ICurrentUserService currentUser)
        {
            _factory = factory;
            _currentUser = currentUser;
        }

        public async Task<AiSettings> GetAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var existing = await db.AiSettings.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId);
            if (existing is not null) return existing;

            var created = new AiSettings { Id = Guid.NewGuid(), UserId = userId };
            db.AiSettings.Add(created);
            try
            {
                await db.SaveChangesAsync();
                return created;
            }
            catch (DbUpdateException)
            {
                // ponytail: lost the create race to a concurrent first call — re-fetch the winner's row.
                return await db.AiSettings.AsNoTracking().FirstAsync(s => s.UserId == userId);
            }
        }

        public async Task SaveAsync(AiSettings settings)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var existing = await db.AiSettings.FirstOrDefaultAsync(s => s.UserId == userId)
                ?? throw new InvalidOperationException("Settings row missing — call GetAsync first.");
            existing.ArticleSummaryLength = settings.ArticleSummaryLength;
            existing.ConceptBodyLength = settings.ConceptBodyLength;
            existing.ResponseStyle = settings.ResponseStyle;
            existing.AudienceLevel = settings.AudienceLevel;
            existing.IncludeCodeExamples = settings.IncludeCodeExamples;
            existing.DefaultCodeLanguage = settings.DefaultCodeLanguage;
            existing.IncludeRealWorldContext = settings.IncludeRealWorldContext;
            existing.Temperature = Math.Clamp(settings.Temperature, 0.0, 2.0);
            await db.SaveChangesAsync();
        }
    }
}

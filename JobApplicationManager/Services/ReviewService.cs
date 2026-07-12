using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using Microsoft.EntityFrameworkCore;

namespace JobApplicationManager.Services
{
    public class ReviewService : IReviewService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentUserService _currentUser;

        public ReviewService(IDbContextFactory<ApplicationDbContext> factory, ICurrentUserService currentUser)
        {
            _factory = factory;
            _currentUser = currentUser;
        }

        public async Task<List<Note>> GetDueAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var now = DateTime.UtcNow;
            // Due = has a record past its date, OR never reviewed at all.
            return await db.Notes.AsNoTracking()
                .Where(n => n.UserId == userId)
                .Include(n => n.Category)
                .Where(n => db.ReviewRecords
                    .Where(r => r.NoteId == n.Id)
                    .All(r => r.NextDueDate <= now))   // vacuously true when no record exists
                .OrderBy(n => n.CreatedDateTime)
                .ToListAsync();
        }

        public async Task RecordReviewAsync(Guid noteId, int quality)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var owned = await db.Notes.AnyAsync(n => n.Id == noteId && n.UserId == userId);
            if (!owned) return;

            var record = await db.ReviewRecords.FirstOrDefaultAsync(r => r.NoteId == noteId)
                ?? db.ReviewRecords.Add(new ReviewRecord { Id = Guid.NewGuid(), NoteId = noteId }).Entity;

            var next = Sm2.Next(quality, record.Repetitions, record.EaseFactor, record.IntervalDays);
            record.LastReviewedDate = DateTime.UtcNow;
            record.NextDueDate = DateTime.UtcNow.AddDays(next.IntervalDays);
            record.EaseFactor = next.EaseFactor;
            record.IntervalDays = next.IntervalDays;
            record.Repetitions = next.Repetitions;
            record.ConfidenceScore = quality;
            await db.SaveChangesAsync();
        }

        public async Task<ReviewDashboard> GetDashboardAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var now = DateTime.UtcNow;

            var records = await db.ReviewRecords.AsNoTracking()
                .Where(r => r.Note!.UserId == userId)
                .Select(r => new { r.NextDueDate, r.ConfidenceScore, CategoryName = r.Note!.Category!.CategoryName })
                .ToListAsync();

            var neverReviewed = await db.Notes.AsNoTracking()
                .CountAsync(n => n.UserId == userId && !db.ReviewRecords.Any(r => r.NoteId == n.Id));

            var byCategory = records
                .Where(r => r.ConfidenceScore.HasValue)
                .GroupBy(r => r.CategoryName)
                .Select(g => new CategoryConfidence(g.Key, Math.Round(g.Average(x => x.ConfidenceScore!.Value), 2), g.Count()))
                .OrderBy(c => c.AverageConfidence)
                .ToList();

            return new ReviewDashboard(
                DueTodayCount: records.Count(r => r.NextDueDate <= now) + neverReviewed,
                TotalTracked: records.Count + neverReviewed,
                ByCategory: byCategory);
        }
    }
}

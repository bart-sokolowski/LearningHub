using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using JobApplicationManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JobApplicationManager.Tests
{
    public class ReviewServiceTests : IDisposable
    {
        private const string UserId = "user-1";
        private readonly SqliteConnection _connection;
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ReviewService _service;
        private readonly Guid _noteId = Guid.NewGuid();

        private class FakeCurrentUser : ICurrentUserService
        {
            public Task<string?> GetUserIdAsync() => Task.FromResult<string?>(UserId);
            public Task<string> RequireUserIdAsync() => Task.FromResult(UserId);
        }

        private class Factory : IDbContextFactory<ApplicationDbContext>
        {
            private readonly DbContextOptions<ApplicationDbContext> _options;
            public Factory(DbContextOptions<ApplicationDbContext> options) => _options = options;
            public ApplicationDbContext CreateDbContext() => new(_options);
        }

        public ReviewServiceTests()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(_connection)
                .Options;
            using (var db = new ApplicationDbContext(options))
            {
                db.Database.EnsureCreated();
                db.Users.Add(new JobApplicationManager.Models.ApplicationUser
                {
                    Id = UserId,
                    UserName = "test@example.com",
                    Email = "test@example.com"
                });
                var category = new Category { Id = Guid.NewGuid(), UserId = UserId, CategoryName = "General" };
                db.Categories.Add(category);
                db.Notes.Add(new Note
                {
                    Id = _noteId,
                    UserId = UserId,
                    Title = "Test note",
                    Description = "Body",
                    CategoryId = category.Id
                });
                db.SaveChanges();
            }
            _factory = new Factory(options);
            _service = new ReviewService(_factory, new FakeCurrentUser());
        }

        public void Dispose() => _connection.Dispose();

        [Fact]
        public async Task RecordReviewAsync_FirstReview_CreatesRecord_SecondReview_Reschedules()
        {
            await _service.RecordReviewAsync(_noteId, quality: 4);

            await using (var db = await _factory.CreateDbContextAsync())
            {
                var record = await db.ReviewRecords.SingleAsync(r => r.NoteId == _noteId);
                Assert.Equal(1, record.IntervalDays);
                Assert.Equal(1, record.Repetitions);
                Assert.Equal(4, record.ConfidenceScore);
                Assert.NotNull(record.LastReviewedDate);
            }

            await _service.RecordReviewAsync(_noteId, quality: 4);

            await using (var db = await _factory.CreateDbContextAsync())
            {
                var records = await db.ReviewRecords.Where(r => r.NoteId == _noteId).ToListAsync();
                Assert.Single(records);
                Assert.Equal(6, records[0].IntervalDays);
                Assert.Equal(2, records[0].Repetitions);
            }
        }

        [Fact]
        public async Task GetDueAsync_ReturnsNeverReviewedNotes_ExcludesFutureDue()
        {
            var due = await _service.GetDueAsync();
            Assert.Single(due);
            Assert.Equal(_noteId, due[0].Id);

            await _service.RecordReviewAsync(_noteId, quality: 5);

            due = await _service.GetDueAsync();
            Assert.Empty(due);
        }
    }
}

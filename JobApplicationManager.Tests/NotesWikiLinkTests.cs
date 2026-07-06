using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using JobApplicationManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JobApplicationManager.Tests
{
    public class NotesWikiLinkTests : IDisposable
    {
        private const string UserId = "user-1";
        private readonly SqliteConnection _connection;
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly NotesService _service;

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

        public NotesWikiLinkTests()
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
                db.SaveChanges();
            }
            _factory = new Factory(options);
            _service = new NotesService(_factory, new FakeCurrentUser());
        }

        public void Dispose() => _connection.Dispose();

        [Fact]
        public void ExtractNoteLinks_FindsGuidsInHrefs_IgnoresOtherLinks()
        {
            var a = Guid.NewGuid();
            var b = Guid.NewGuid();
            var html = $@"<p><a href=""/notes/{a}"">One</a> and "
                     + $@"<a href=""/notes/{b}"">Two</a> and "
                     + @"<a href=""https://example.com"">External</a> and "
                     + $@"<a href=""/notes/{a}"">One again</a></p>";

            var links = NotesService.ExtractNoteLinks(html);

            Assert.Equal(new[] { a, b }, links);
        }

        [Fact]
        public async Task SavingNoteWithWikiLink_CreatesLinkedNoteRow_AdditiveOnly()
        {
            var category = new Category { Id = Guid.NewGuid(), CategoryName = "Test", CreatedDateTime = DateTime.UtcNow };
            await using (var db = await _factory.CreateDbContextAsync())
            {
                db.Categories.Add(category);
                await db.SaveChangesAsync();
            }

            var target = await _service.CreateAsync(new Note
            {
                Id = Guid.NewGuid(),
                Title = "Target",
                Description = "<p>plain</p>",
                CategoryId = category.Id
            });

            // Create a note whose body wiki-links the target
            var source = await _service.CreateAsync(new Note
            {
                Id = Guid.NewGuid(),
                Title = "Source",
                Description = $@"<p>See <a href=""/notes/{target.Id}"">Target</a></p>",
                CategoryId = category.Id
            });

            await using (var db = await _factory.CreateDbContextAsync())
            {
                var link = Assert.Single(db.LinkedNotes);
                Assert.Equal(source.Id, link.SourceNoteId);
                Assert.Equal(target.Id, link.TargetNoteId);
            }

            // Editing the text to REMOVE the link must not delete the row (additive sync)
            source.Description = "<p>no links anymore</p>";
            await _service.UpdateAsync(source);

            await using (var db = await _factory.CreateDbContextAsync())
            {
                Assert.Equal(1, await db.LinkedNotes.CountAsync());
            }

            // Re-saving with the link again must not duplicate the row
            source.Description = $@"<p>Back: <a href=""/notes/{target.Id}"">Target</a></p>";
            await _service.UpdateAsync(source);

            await using (var db = await _factory.CreateDbContextAsync())
            {
                Assert.Equal(1, await db.LinkedNotes.CountAsync());
            }
        }
    }
}

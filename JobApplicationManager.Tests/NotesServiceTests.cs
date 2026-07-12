using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using JobApplicationManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JobApplicationManager.Tests
{
    public class NotesServiceTests : IDisposable
    {
        private const string UserId = "user-1";
        private readonly SqliteConnection _connection;
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly NotesService _service;
        private readonly Guid _categoryId = Guid.NewGuid();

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

        public NotesServiceTests()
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
                db.Categories.Add(new Category
                {
                    Id = _categoryId,
                    UserId = UserId,
                    CategoryName = "General",
                    CreatedDateTime = DateTime.UtcNow
                });
                db.SaveChanges();
            }
            _factory = new Factory(options);
            _service = new NotesService(_factory, new FakeCurrentUser());
        }

        public void Dispose() => _connection.Dispose();

        [Fact]
        public async Task UpdateAsync_AiGeneratedNote_BodyChanged_SetsWasEdited()
        {
            var created = await _service.CreateAsync(new Note
            {
                Id = Guid.NewGuid(),
                Title = "Concept",
                Description = "<p>original</p>",
                CategoryId = _categoryId,
                IsAiGenerated = true
            });

            created.Description = "<p>edited by user</p>";
            var updated = await _service.UpdateAsync(created);

            Assert.True(updated.WasEdited);
            Assert.True(updated.IsAiGenerated);
        }

        [Fact]
        public async Task UpdateAsync_NonAiNote_BodyChanged_DoesNotSetWasEdited()
        {
            var created = await _service.CreateAsync(new Note
            {
                Id = Guid.NewGuid(),
                Title = "Note",
                Description = "<p>original</p>",
                CategoryId = _categoryId,
                IsAiGenerated = false
            });

            created.Description = "<p>edited by user</p>";
            var updated = await _service.UpdateAsync(created);

            Assert.False(updated.WasEdited);
            Assert.False(updated.IsAiGenerated);
        }

        [Fact]
        public async Task UpdateAsync_AiGeneratedNote_BodyUnchanged_DoesNotSetWasEdited()
        {
            var created = await _service.CreateAsync(new Note
            {
                Id = Guid.NewGuid(),
                Title = "Concept",
                Description = "<p>original</p>",
                CategoryId = _categoryId,
                IsAiGenerated = true
            });

            created.Description = "<p>original</p>";
            var updated = await _service.UpdateAsync(created);

            Assert.False(updated.WasEdited);
        }

        [Fact]
        public async Task UpdateAsync_AiGeneratedNote_SameTextDifferentHtmlFormatting_DoesNotSetWasEdited()
        {
            var created = await _service.CreateAsync(new Note
            {
                Id = Guid.NewGuid(),
                Title = "Concept",
                Description = "<p>hello world</p>",
                CategoryId = _categoryId,
                IsAiGenerated = true
            });

            created.Description = "<p>hello <strong>world</strong></p>";
            var updated = await _service.UpdateAsync(created);

            Assert.False(updated.WasEdited);
        }

        [Fact]
        public async Task UpdateAsync_EditModalGeneratesBody_SetsIsAiGenerated()
        {
            var created = await _service.CreateAsync(new Note
            {
                Id = Guid.NewGuid(),
                Title = "Note",
                Description = "<p>manual</p>",
                CategoryId = _categoryId,
                IsAiGenerated = false
            });

            created.Description = "<p>ai generated body</p>";
            created.IsAiGenerated = true;
            var updated = await _service.UpdateAsync(created);

            Assert.True(updated.IsAiGenerated);
        }

        [Fact]
        public void Sanitize_KeepsAllowedInlineStyles_StripsScriptsAndEventHandlers()
        {
            var input = "<p style=\"color:red;background-color:yellow\">hello</p>" +
                        "<script>alert(1)</script>" +
                        "<img src=x onerror=alert(1)>";

            var result = NotesService.Sanitize(input);

            // AngleSharp.Css normalizes values (e.g. color:red -> rgba(255, 0, 0, 1)); assert the
            // properties survive sanitization at all, not their exact serialized form.
            Assert.Contains("color:", result);
            Assert.Contains("background-color:", result);
            Assert.DoesNotContain("<script", result, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("alert(1)", result);
            Assert.DoesNotContain("onerror", result, StringComparison.OrdinalIgnoreCase);
        }
    }
}

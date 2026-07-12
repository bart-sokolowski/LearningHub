using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using JobApplicationManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JobApplicationManager.Tests
{
    public class AiSettingsServiceTests : IDisposable
    {
        private const string UserId = "user-1";
        private readonly SqliteConnection _connection;
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly AiSettingsService _service;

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

        // On its first SaveChangesAsync, inserts a competing row for the same user via a
        // separate context on the same connection, then calls base.SaveChangesAsync — which
        // now collides with the unique UserId index and throws DbUpdateException. This
        // exercises GetAsync's race-guard catch branch deterministically.
        private class RaceInjectingDbContext : ApplicationDbContext
        {
            private readonly DbContextOptions<ApplicationDbContext> _options;
            private bool _injected;

            public RaceInjectingDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
                => _options = options;

            public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            {
                if (!_injected)
                {
                    _injected = true;
                    using var winner = new ApplicationDbContext(_options);
                    winner.AiSettings.Add(new AiSettings { Id = Guid.NewGuid(), UserId = UserId });
                    await winner.SaveChangesAsync(cancellationToken);
                }

                return await base.SaveChangesAsync(cancellationToken);
            }
        }

        private class RaceInjectingFactory : IDbContextFactory<ApplicationDbContext>
        {
            private readonly DbContextOptions<ApplicationDbContext> _options;
            private bool _first = true;

            public RaceInjectingFactory(DbContextOptions<ApplicationDbContext> options) => _options = options;

            public ApplicationDbContext CreateDbContext()
            {
                if (_first)
                {
                    _first = false;
                    return new RaceInjectingDbContext(_options);
                }

                return new ApplicationDbContext(_options);
            }
        }

        public AiSettingsServiceTests()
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
            _service = new AiSettingsService(_factory, new FakeCurrentUser());
        }

        public void Dispose() => _connection.Dispose();

        [Fact]
        public async Task GetAsync_FirstCall_CreatesRowWithDefaults()
        {
            var settings = await _service.GetAsync();

            Assert.Equal(UserId, settings.UserId);
            Assert.Equal(LengthPreset.Medium, settings.ArticleSummaryLength);
            Assert.Equal(LengthPreset.Medium, settings.ConceptBodyLength);
            Assert.Equal(ResponseStyle.Informative, settings.ResponseStyle);
            Assert.Equal(AudienceLevel.Intermediate, settings.AudienceLevel);
            Assert.True(settings.IncludeCodeExamples);
            Assert.Equal("csharp", settings.DefaultCodeLanguage);
            Assert.True(settings.IncludeRealWorldContext);
            Assert.Equal(0.7, settings.Temperature);

            await using var db = await _factory.CreateDbContextAsync();
            Assert.Equal(1, await db.AiSettings.CountAsync());
        }

        [Fact]
        public async Task GetAsync_SecondCall_ReturnsSameRow()
        {
            var first = await _service.GetAsync();
            var second = await _service.GetAsync();

            Assert.Equal(first.Id, second.Id);

            await using var db = await _factory.CreateDbContextAsync();
            Assert.Equal(1, await db.AiSettings.CountAsync());
        }

        [Fact]
        public async Task GetAsync_ConcurrentCreateRace_ReturnsWinnersRowWithoutThrowing()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
            var raceFactory = new RaceInjectingFactory(options);
            var service = new AiSettingsService(raceFactory, new FakeCurrentUser());

            var settings = await service.GetAsync();

            Assert.Equal(UserId, settings.UserId);

            await using var db = await _factory.CreateDbContextAsync();
            var rows = await db.AiSettings.Where(s => s.UserId == UserId).ToListAsync();
            Assert.Single(rows);
            Assert.Equal(rows[0].Id, settings.Id);
        }

        [Theory]
        [InlineData(-5.0, 0.0)]
        [InlineData(5.0, 2.0)]
        [InlineData(1.2, 1.2)]
        public async Task SaveAsync_ClampsTemperature(double input, double expected)
        {
            var settings = await _service.GetAsync();
            settings.Temperature = input;

            await _service.SaveAsync(settings);

            await using var db = await _factory.CreateDbContextAsync();
            var saved = await db.AiSettings.SingleAsync(s => s.UserId == UserId);
            Assert.Equal(expected, saved.Temperature);
        }

        [Fact]
        public async Task SaveAsync_PersistsChangedValues()
        {
            var settings = await _service.GetAsync();
            settings.ArticleSummaryLength = LengthPreset.Long;
            settings.ConceptBodyLength = LengthPreset.Short;
            settings.ResponseStyle = ResponseStyle.Eli5;
            settings.AudienceLevel = AudienceLevel.Advanced;
            settings.IncludeCodeExamples = false;
            settings.DefaultCodeLanguage = "python";
            settings.IncludeRealWorldContext = false;
            settings.Temperature = 1.1;

            await _service.SaveAsync(settings);

            await using var db = await _factory.CreateDbContextAsync();
            var saved = await db.AiSettings.SingleAsync(s => s.UserId == UserId);
            Assert.Equal(LengthPreset.Long, saved.ArticleSummaryLength);
            Assert.Equal(LengthPreset.Short, saved.ConceptBodyLength);
            Assert.Equal(ResponseStyle.Eli5, saved.ResponseStyle);
            Assert.Equal(AudienceLevel.Advanced, saved.AudienceLevel);
            Assert.False(saved.IncludeCodeExamples);
            Assert.Equal("python", saved.DefaultCodeLanguage);
            Assert.False(saved.IncludeRealWorldContext);
            Assert.Equal(1.1, saved.Temperature);
        }
    }
}

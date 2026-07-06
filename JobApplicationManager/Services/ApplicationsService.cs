using JobApplicationManager.Data;
using JobApplicationManager.Models;
using Microsoft.EntityFrameworkCore;

namespace JobApplicationManager.Services
{
    public class ApplicationsService : IApplicationsService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentUserService _currentUser;

        public ApplicationsService(IDbContextFactory<ApplicationDbContext> factory, ICurrentUserService currentUser)
        {
            _factory = factory;
            _currentUser = currentUser;
        }

        public async Task<List<JobApplication>> GetAllAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            return await db.JobApplications
                .AsNoTracking()
                .Where(j => j.UserId == userId)
                .OrderByDescending(j => j.AppliedDate)
                .ToListAsync();
        }

        public async Task<JobApplication?> GetAsync(int id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            return await db.JobApplications
                .AsNoTracking()
                .FirstOrDefaultAsync(j => j.Id == id && j.UserId == userId);
        }

        public async Task<JobApplication> CreateAsync(JobApplication application)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            application.UserId = userId;
            application.CreatedAt = DateTime.UtcNow;
            db.JobApplications.Add(application);
            await db.SaveChangesAsync();
            return application;
        }

        public async Task UpdateAsync(JobApplication application)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            var owned = await db.JobApplications
                .AnyAsync(j => j.Id == application.Id && j.UserId == userId);
            if (!owned) return;

            application.UserId = userId;
            db.JobApplications.Update(application);
            await db.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var application = await db.JobApplications
                .FirstOrDefaultAsync(j => j.Id == id && j.UserId == userId);
            if (application == null) return;

            // Updates and scheduled events are removed by cascade delete
            db.JobApplications.Remove(application);
            await db.SaveChangesAsync();
        }

        public async Task UpdateStatusAsync(int id, ApplicationStatus status, string? note = null)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var application = await db.JobApplications
                .FirstOrDefaultAsync(j => j.Id == id && j.UserId == userId);
            if (application == null) return;

            application.Status = status;

            var message = note ?? status switch
            {
                ApplicationStatus.ResponseReceived => "Response received",
                ApplicationStatus.InterviewScheduled => "Interview scheduled",
                ApplicationStatus.OfferReceived => "Offer received",
                ApplicationStatus.Accepted => "Offer accepted",
                ApplicationStatus.Rejected => "Application rejected",
                ApplicationStatus.Archived => "Application archived",
                _ => $"Status changed to {status}"
            };

            await ShiftUpdatesDownAsync(db, id);
            db.ApplicationUpdates.Add(new ApplicationUpdate
            {
                JobApplicationId = id,
                Note = message,
                CreatedAt = DateTime.UtcNow,
                SortOrder = 0
            });

            await db.SaveChangesAsync();
        }

        public async Task SaveJobDescriptionSummaryAsync(int id, string summary)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var application = await db.JobApplications
                .FirstOrDefaultAsync(j => j.Id == id && j.UserId == userId);
            if (application == null) return;

            application.JobDescriptionSummary = summary;
            await db.SaveChangesAsync();
        }

        public async Task<List<ApplicationUpdate>> GetUpdatesAsync(int applicationId)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            return await db.ApplicationUpdates
                .AsNoTracking()
                .Where(u => u.JobApplicationId == applicationId && u.JobApplication!.UserId == userId)
                .OrderBy(u => u.SortOrder)
                .ThenByDescending(u => u.CreatedAt)
                .ToListAsync();
        }

        public async Task AddUpdateAsync(int applicationId, string note)
        {
            if (string.IsNullOrWhiteSpace(note)) return;

            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            var owned = await db.JobApplications
                .AnyAsync(j => j.Id == applicationId && j.UserId == userId);
            if (!owned) return;

            await ShiftUpdatesDownAsync(db, applicationId);
            db.ApplicationUpdates.Add(new ApplicationUpdate
            {
                JobApplicationId = applicationId,
                Note = note.Trim(),
                CreatedAt = DateTime.UtcNow,
                SortOrder = 0
            });
            await db.SaveChangesAsync();
        }

        public async Task DeleteUpdateAsync(int updateId)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var update = await db.ApplicationUpdates
                .FirstOrDefaultAsync(u => u.Id == updateId && u.JobApplication!.UserId == userId);
            if (update == null) return;
            db.ApplicationUpdates.Remove(update);
            await db.SaveChangesAsync();
        }

        public async Task ReorderUpdatesAsync(int applicationId, int[] orderedIds)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var updates = await db.ApplicationUpdates
                .Where(u => u.JobApplicationId == applicationId && u.JobApplication!.UserId == userId)
                .ToListAsync();

            for (int i = 0; i < orderedIds.Length; i++)
            {
                var update = updates.FirstOrDefault(u => u.Id == orderedIds[i]);
                if (update != null) update.SortOrder = i;
            }
            await db.SaveChangesAsync();
        }

        public async Task<List<ScheduledEvent>> GetEventsAsync(int applicationId)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            return await db.ScheduledEvents
                .AsNoTracking()
                .Where(e => e.JobApplicationId == applicationId && e.JobApplication!.UserId == userId)
                .OrderBy(e => e.ScheduledFor)
                .ToListAsync();
        }

        public async Task<List<ScheduledEvent>> GetUpcomingEventsAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var now = DateTime.Now;
            return await db.ScheduledEvents
                .AsNoTracking()
                .Include(e => e.JobApplication)
                .Where(e => e.ScheduledFor > now && e.JobApplication!.UserId == userId)
                .OrderBy(e => e.ScheduledFor)
                .ToListAsync();
        }

        public async Task<List<JobApplication>> GetStaleApplicationsAsync(int days)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var cutoff = DateTime.UtcNow.AddDays(-days);

            // "Stale" = still in play, but nothing logged (applied or updated) since cutoff
            return await db.JobApplications.AsNoTracking()
                .Where(a => a.UserId == userId
                    && a.Status != ApplicationStatus.Archived
                    && a.Status != ApplicationStatus.Rejected
                    && a.Status != ApplicationStatus.Accepted
                    && a.AppliedDate <= cutoff
                    && !a.Updates!.Any(u => u.CreatedAt > cutoff))
                .OrderBy(a => a.AppliedDate)
                .ToListAsync();
        }

        public async Task AddEventAsync(ScheduledEvent scheduledEvent)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            var owned = await db.JobApplications
                .AnyAsync(j => j.Id == scheduledEvent.JobApplicationId && j.UserId == userId);
            if (!owned) return;

            scheduledEvent.CreatedAt = DateTime.UtcNow;
            db.ScheduledEvents.Add(scheduledEvent);
            await db.SaveChangesAsync();
        }

        public async Task DeleteEventAsync(int eventId)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var scheduledEvent = await db.ScheduledEvents
                .FirstOrDefaultAsync(e => e.Id == eventId && e.JobApplication!.UserId == userId);
            if (scheduledEvent == null) return;
            db.ScheduledEvents.Remove(scheduledEvent);
            await db.SaveChangesAsync();
        }

        private static Task<int> ShiftUpdatesDownAsync(ApplicationDbContext db, int applicationId)
        {
            return db.ApplicationUpdates
                .Where(u => u.JobApplicationId == applicationId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.SortOrder, u => u.SortOrder + 1));
        }
    }
}

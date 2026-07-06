using JobApplicationManager.Models;

namespace JobApplicationManager.Services
{
    public interface IApplicationsService
    {
        Task<List<JobApplication>> GetAllAsync();
        Task<JobApplication?> GetAsync(int id);
        Task<JobApplication> CreateAsync(JobApplication application);
        Task UpdateAsync(JobApplication application);
        Task DeleteAsync(int id);
        Task UpdateStatusAsync(int id, ApplicationStatus status, string? note = null);
        Task SaveJobDescriptionSummaryAsync(int id, string summary);

        Task<List<ApplicationUpdate>> GetUpdatesAsync(int applicationId);
        Task AddUpdateAsync(int applicationId, string note);
        Task DeleteUpdateAsync(int updateId);
        Task ReorderUpdatesAsync(int applicationId, int[] orderedIds);

        Task<List<ScheduledEvent>> GetEventsAsync(int applicationId);
        Task<List<ScheduledEvent>> GetUpcomingEventsAsync();
        Task<List<JobApplication>> GetStaleApplicationsAsync(int days);
        Task AddEventAsync(ScheduledEvent scheduledEvent);
        Task DeleteEventAsync(int eventId);
    }
}

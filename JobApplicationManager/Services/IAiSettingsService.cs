using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public interface IAiSettingsService
    {
        Task<AiSettings> GetAsync();       // get-or-create defaults for current user
        Task SaveAsync(AiSettings settings);
    }
}

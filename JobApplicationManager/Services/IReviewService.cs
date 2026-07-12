using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public record CategoryConfidence(string CategoryName, double AverageConfidence, int NoteCount);
    public record ReviewDashboard(int DueTodayCount, int TotalTracked, List<CategoryConfidence> ByCategory);

    public interface IReviewService
    {
        Task<List<Note>> GetDueAsync();
        Task RecordReviewAsync(Guid noteId, int quality);
        Task<ReviewDashboard> GetDashboardAsync();
    }
}

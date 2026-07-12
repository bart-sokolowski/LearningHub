using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public interface IArticlesService
    {
        Task<List<Article>> GetDigestAsync(bool includeDismissed = false);
        Task<Article?> GetAsync(Guid id);
        Task<bool> ExistsByUrlAsync(string url);
        Task AddAsync(Article article);
        Task SetStatusAsync(Guid id, ArticleStatus status);
    }
}

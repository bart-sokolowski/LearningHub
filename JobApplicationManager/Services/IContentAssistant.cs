using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public interface IContentAssistant
    {
        bool IsConfigured { get; }
        Task<string> GenerateConceptBodyAsync(string title, string description, AiSettings settings, CancellationToken ct = default);
        Task<string> SummarizeArticleAsync(string articleText, AiSettings settings, CancellationToken ct = default);
        Task<string> AnswerQuickQuestionAsync(string question, AiSettings settings, CancellationToken ct = default);
    }
}

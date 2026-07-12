using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models.LearningHub
{
    public enum ArticleStatus { New, Saved, Dismissed, Promoted }

    // ponytail: digest articles are app-global (personal install); add UserId if a second user ever cares
    public class Article
    {
        public Guid Id { get; set; }
        [Required, MaxLength(300)]
        public string Title { get; set; } = string.Empty;
        [Required, MaxLength(2000)]
        public string Url { get; set; } = string.Empty;
        [MaxLength(100)]
        public string SourceName { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;      // AI summary (plain text)
        [MaxLength(150)]
        public string? AutoCategory { get; set; }                 // keyword-matched, Task 12
        public DateTime PublishedDate { get; set; }
        public DateTime FetchedDate { get; set; } = DateTime.UtcNow;
        public ArticleStatus Status { get; set; } = ArticleStatus.New;
    }
}

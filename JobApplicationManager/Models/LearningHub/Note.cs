using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models.LearningHub
{
    public class Note
    {
        public Guid Id { get; set; }
        [Required, MaxLength(200)]
        public string Title { get; set; } = string.Empty;
        [Required]
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedDateTime { get; set; } = DateTime.UtcNow;
        public Guid CategoryId { get; set; }

        public Category? Category { get; set; }
        public ICollection<LinkedNote> LinkedFrom { get; set; } = new List<LinkedNote>();
        public ICollection<LinkedNote> LinkedTo { get; set; } = new List<LinkedNote>();
    }
}

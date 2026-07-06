using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models.LearningHub
{
    public class Category
    {
        public Guid Id { get; set; }
        public string? UserId { get; set; }
        [Required, MaxLength(150)]
        public string CategoryName { get; set; } = string.Empty;
        public DateTime CreatedDateTime { get; set; } = DateTime.UtcNow;

        public ICollection<Note> Notes { get; set; } = new List<Note>();
    }
}

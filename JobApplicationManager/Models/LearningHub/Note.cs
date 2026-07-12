using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models.LearningHub
{
    public class Note
    {
        public Guid Id { get; set; }
        public string? UserId { get; set; }
        [Required, MaxLength(200)]
        public string Title { get; set; } = string.Empty;
        // Rich text (sanitized HTML); emptiness is validated in the UI
        // because the Quill editor writes this after form validation runs
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedDateTime { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedDateTime { get; set; }
        public Guid CategoryId { get; set; }

        public bool IsPinned { get; set; }

        // Preset accent color key, e.g. "blue" / "green" / "amber"
        [MaxLength(20)]
        public string? Color { get; set; }

        // Comma-separated tags for lightweight filtering
        [MaxLength(300)]
        public string? Tags { get; set; }

        // Concept extension: short user-written description; Description remains the long rich-HTML body
        [MaxLength(500)]
        public string? Summary { get; set; }

        // True when the body came from the AI assistant; WasEdited flips when the user changes it afterwards
        public bool IsAiGenerated { get; set; }
        public bool WasEdited { get; set; }

        // Active recall: when true, viewing/reviewing hides the body until the user submits their own attempt
        public bool RequireRecall { get; set; }

        // Optional link to a job application (e.g. interview prep notes)
        public int? JobApplicationId { get; set; }

        // Flashcard notes appear in /notes/review: title = question, body = answer
        public bool IsFlashcard { get; set; }

        public Category? Category { get; set; }
        public ICollection<LinkedNote> LinkedFrom { get; set; } = new List<LinkedNote>();
        public ICollection<LinkedNote> LinkedTo { get; set; } = new List<LinkedNote>();
    }
}

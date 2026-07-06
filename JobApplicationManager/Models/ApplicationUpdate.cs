using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models
{
    public class ApplicationUpdate
    {
        public int Id { get; set; }

        public int JobApplicationId { get; set; }

        public JobApplication? JobApplication { get; set; }

        [Required]
        public string Note { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int SortOrder { get; set; } = 0;
    }
}

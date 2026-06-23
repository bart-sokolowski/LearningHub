using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models;

public class ScheduledEvent
{
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string EventName { get; set; } = "";

    public DateTime ScheduledFor { get; set; } = DateTime.Now;

    [MaxLength(500)]
    public string? MeetingUrl { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    public int JobApplicationId { get; set; }
    public JobApplication? JobApplication { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

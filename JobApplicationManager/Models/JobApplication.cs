using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models
{
    public enum ApplicationStatus
    {
        Created,
        ResponseReceived,
        InterviewScheduled,
        OfferReceived,
        Accepted,
        Rejected,
        Archived
    }

    public enum WorkMode
    {
        OnSite,
        Hybrid,
        Remote,
        Other
    }

    public enum ApplicationPriority
    {
        Low,
        Medium,
        High
    }

    public class JobApplication
    {
        public int Id { get; set; }

        public string? UserId { get; set; }
        public ApplicationUser? User { get; set; }

        [Required]
        public string CompanyName { get; set; } = "";

        [MaxLength(150)]
        public string? JobTitle { get; set; }

        [MaxLength(150)]
        public string? Location { get; set; }

        [MaxLength(500)]
        public string? JobPostingUrl { get; set; }

        // Full job description text — feeds the AI summarizer
        public string? JobDescription { get; set; }

        // Cached AI summary of the job description
        public string? JobDescriptionSummary { get; set; }

        public string? CompanyWebsite { get; set; }

        public string? HiringManager { get; set; }

        [MaxLength(200)]
        public string? ContactEmail { get; set; }

        [MaxLength(50)]
        public string? ContactPhone { get; set; }

        public string? AppliedVia { get; set; }

        public string? SalaryBracket { get; set; }

        public ApplicationPriority? Priority { get; set; }

        public DateTime? NextFollowUpDate { get; set; }

        [MaxLength(500)]
        public string? RejectionReason { get; set; }

        public DateTime AppliedDate { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ApplicationStatus Status { get; set; } = ApplicationStatus.Created;

        public WorkMode? WorkMode { get; set; }

        public string? Notes { get; set; }

        public ICollection<ApplicationUpdate>? Updates { get; set; }
        public ICollection<ScheduledEvent>? ScheduledEvents { get; set; }
    }
}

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

    public class JobApplication
    {
        public int Id { get; set; }

        [Required]
        public string CompanyName { get; set; } = "";

        public string? CompanyWebsite { get; set; }

        public string? HiringManager { get; set; }

        public string? AppliedVia { get; set; }

        public string? SalaryBracket { get; set; }

        public DateTime AppliedDate { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ApplicationStatus Status { get; set; } = ApplicationStatus.Created;

        public WorkMode? WorkMode { get; set; }

        public string? Notes { get; set; }

        public ICollection<ApplicationUpdate>? Updates { get; set; }
        public ICollection<ScheduledEvent>? ScheduledEvents { get; set; }
    }
}

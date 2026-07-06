using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace JobApplicationManager.Models
{
    public class ApplicationUser : IdentityUser
    {
        [MaxLength(100)]
        public string? DisplayName { get; set; }

        // Professional headline, e.g. "Full-Stack .NET Developer"
        [MaxLength(150)]
        public string? Headline { get; set; }

        [MaxLength(100)]
        public string? Location { get; set; }

        [MaxLength(300)]
        public string? LinkedInUrl { get; set; }

        [MaxLength(300)]
        public string? GitHubUrl { get; set; }

        [MaxLength(300)]
        public string? PortfolioUrl { get; set; }

        [MaxLength(2000)]
        public string? Summary { get; set; }

        // Comma-separated list, feeds the business card and AI matching
        [MaxLength(500)]
        public string? Skills { get; set; }

        // When true, the public resume page at /u/{PublicSlug} is reachable
        // anonymously and the business-card QR points at it.
        public bool IsPublicProfile { get; set; }

        // Stable, URL-friendly handle for the public profile page. Assigned once
        // when the profile is first made public and kept even if the name changes.
        [MaxLength(80)]
        public string? PublicSlug { get; set; }

        // User-defined resume sections (Experience, Volunteering, Hobbies...) as a
        // JSON array of ResumeSection. Shown on the profile + public resume page.
        public string? CustomSectionsJson { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Momentum: applications-per-week target shown as the dashboard goal ring
        public int WeeklyGoal { get; set; } = 5;

        // Comma-separated milestone keys already celebrated (first_app, first_response, ...)
        [MaxLength(300)]
        public string? SeenMilestones { get; set; }

        // Secret token for the anonymous /calendar/{token}.ics subscribe feed
        [MaxLength(64)]
        public string? CalendarToken { get; set; }
    }
}

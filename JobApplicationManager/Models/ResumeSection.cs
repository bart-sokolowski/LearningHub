namespace JobApplicationManager.Models
{
    /// <summary>
    /// A user-defined resume section (e.g. Experience, Volunteering, Hobbies).
    /// Stored as a JSON array on <see cref="ApplicationUser.CustomSectionsJson"/>.
    /// </summary>
    public class ResumeSection
    {
        public string Title { get; set; } = "";
        public string Content { get; set; } = "";
    }
}

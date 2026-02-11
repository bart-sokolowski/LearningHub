namespace JobApplicationManager.Models.LearningHub
{
    public class LinkedNote
    {
        public Guid Id { get; set; }
        public Guid SourceNoteId { get; set; }
        public Guid TargetNoteId { get; set; }
        public DateTime CreatedDateTime { get; set; } = DateTime.UtcNow;

        public Note? SourceNote { get; set; }
        public Note? TargetNote { get; set; }
    }
}

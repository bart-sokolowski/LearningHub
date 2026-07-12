namespace JobApplicationManager.Models.LearningHub
{
    public class ReviewRecord
    {
        public Guid Id { get; set; }
        public Guid NoteId { get; set; }
        public DateTime? LastReviewedDate { get; set; }
        public DateTime NextDueDate { get; set; } = DateTime.UtcNow;
        public double EaseFactor { get; set; } = 2.5;
        public int IntervalDays { get; set; }
        public int Repetitions { get; set; }
        public int? ConfidenceScore { get; set; } // last 1-5 rating
        public Note? Note { get; set; }
    }
}

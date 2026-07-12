using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models.LearningHub
{
    public enum LengthPreset { Short, Medium, Long }
    public enum ResponseStyle { Casual, Informative, Eli5, ConciseBullets, ExamPrep }
    public enum AudienceLevel { Beginner, Intermediate, Advanced }

    // One row per user; created lazily with defaults.
    public class AiSettings
    {
        public Guid Id { get; set; }
        public string? UserId { get; set; }
        public LengthPreset ArticleSummaryLength { get; set; } = LengthPreset.Medium;
        public LengthPreset ConceptBodyLength { get; set; } = LengthPreset.Medium;
        public ResponseStyle ResponseStyle { get; set; } = ResponseStyle.Informative;
        public AudienceLevel AudienceLevel { get; set; } = AudienceLevel.Intermediate;
        public bool IncludeCodeExamples { get; set; } = true;
        [MaxLength(30)]
        public string DefaultCodeLanguage { get; set; } = "csharp";
        public bool IncludeRealWorldContext { get; set; } = true;
        [Range(0.0, 2.0)]
        public double Temperature { get; set; } = 0.7;
    }
}

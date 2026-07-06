using System.ComponentModel.DataAnnotations;

namespace JobApplicationManager.Models;

public enum DocumentKind
{
    CV,
    CoverLetter,
    Certificate,
    Other
}

public class StoredDocument
{
    public int Id { get; set; }

    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    [Required]
    [MaxLength(260)]
    public string FileName { get; set; } = "";

    // Randomized name on disk so uploads can't collide or be guessed
    [Required]
    [MaxLength(100)]
    public string StoredFileName { get; set; } = "";

    [MaxLength(100)]
    public string ContentType { get; set; } = "application/octet-stream";

    public long SizeBytes { get; set; }

    public DocumentKind Kind { get; set; } = DocumentKind.Other;

    public int? JobApplicationId { get; set; }
    public JobApplication? JobApplication { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

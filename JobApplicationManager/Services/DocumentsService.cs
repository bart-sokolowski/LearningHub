using JobApplicationManager.Data;
using JobApplicationManager.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace JobApplicationManager.Services
{
    public interface IDocumentsService
    {
        Task<List<StoredDocument>> GetAllAsync();
        Task<List<StoredDocument>> GetForApplicationAsync(int jobApplicationId);
        Task<StoredDocument?> GetAsync(int id);
        Task<StoredDocument> SaveAsync(Stream content, string fileName, string contentType, long sizeBytes, DocumentKind kind, int? jobApplicationId);
        Task DeleteAsync(int id);
        /// <summary>Absolute path of the stored file, or null when missing/not owned.</summary>
        Task<string?> GetPhysicalPathAsync(int id);
        Task UpdateAsync(int id, DocumentKind kind, int? jobApplicationId);
    }

    public class DocumentsService : IDocumentsService
    {
        public const long MaxFileSizeBytes = 20 * 1024 * 1024;

        public static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf",
            [".doc"] = "application/msword",
            [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [".txt"] = "text/plain",
            [".png"] = "image/png",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".webp"] = "image/webp"
        };

        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentUserService _currentUser;
        private readonly IWebHostEnvironment _env;

        public DocumentsService(
            IDbContextFactory<ApplicationDbContext> factory,
            ICurrentUserService currentUser,
            IWebHostEnvironment env)
        {
            _factory = factory;
            _currentUser = currentUser;
            _env = env;
        }

        private string GetUserUploadRoot(string userId) =>
            Path.Combine(_env.ContentRootPath, "App_Data", "uploads", userId);

        public async Task<List<StoredDocument>> GetAllAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            return await db.Documents.AsNoTracking()
                .Include(d => d.JobApplication)
                .Where(d => d.UserId == userId)
                .OrderByDescending(d => d.UploadedAt)
                .ToListAsync();
        }

        public async Task<List<StoredDocument>> GetForApplicationAsync(int jobApplicationId)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            return await db.Documents.AsNoTracking()
                .Where(d => d.UserId == userId && d.JobApplicationId == jobApplicationId)
                .OrderByDescending(d => d.UploadedAt)
                .ToListAsync();
        }

        public async Task<StoredDocument?> GetAsync(int id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            return await db.Documents.AsNoTracking()
                .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);
        }

        public async Task<StoredDocument> SaveAsync(Stream content, string fileName, string contentType, long sizeBytes, DocumentKind kind, int? jobApplicationId)
        {
            var userId = await _currentUser.RequireUserIdAsync();

            var extension = Path.GetExtension(fileName);
            if (!AllowedExtensions.TryGetValue(extension, out var safeContentType))
                throw new InvalidOperationException($"File type '{extension}' is not allowed.");
            if (sizeBytes > MaxFileSizeBytes)
                throw new InvalidOperationException("File is larger than 20 MB.");

            var storedFileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            var root = GetUserUploadRoot(userId);
            Directory.CreateDirectory(root);

            var fullPath = Path.Combine(root, storedFileName);
            await using (var fs = File.Create(fullPath))
            {
                await content.CopyToAsync(fs);
            }

            var document = new StoredDocument
            {
                UserId = userId,
                FileName = Path.GetFileName(fileName),
                StoredFileName = storedFileName,
                ContentType = safeContentType,
                SizeBytes = sizeBytes,
                Kind = kind,
                JobApplicationId = jobApplicationId,
                UploadedAt = DateTime.UtcNow
            };

            await using var db = await _factory.CreateDbContextAsync();
            db.Documents.Add(document);
            await db.SaveChangesAsync();
            return document;
        }

        public async Task DeleteAsync(int id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var document = await db.Documents
                .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);
            if (document == null) return;

            db.Documents.Remove(document);
            await db.SaveChangesAsync();

            var path = Path.Combine(GetUserUploadRoot(userId), document.StoredFileName);
            if (File.Exists(path))
            {
                try { File.Delete(path); } catch (IOException) { /* orphan cleanup can happen later */ }
            }
        }

        public async Task<string?> GetPhysicalPathAsync(int id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var document = await db.Documents.AsNoTracking()
                .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);
            if (document == null) return null;

            var path = Path.Combine(GetUserUploadRoot(userId), document.StoredFileName);
            return File.Exists(path) ? path : null;
        }

        public async Task UpdateAsync(int id, DocumentKind kind, int? jobApplicationId)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var document = await db.Documents
                .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);
            if (document == null) return;

            document.Kind = kind;
            document.JobApplicationId = jobApplicationId;
            await db.SaveChangesAsync();
        }
    }
}

using Ganss.Xss;
using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace JobApplicationManager.Services
{
    public class NotesService : INotesService
    {
        private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentUserService _currentUser;

        public NotesService(IDbContextFactory<ApplicationDbContext> factory, ICurrentUserService currentUser)
        {
            _factory = factory;
            _currentUser = currentUser;
        }

        private static HtmlSanitizer CreateSanitizer()
        {
            var sanitizer = new HtmlSanitizer();
            // Quill uses inline color/background styling and checklists
            sanitizer.AllowedAttributes.Add("class");
            sanitizer.AllowedAttributes.Add("data-list");
            sanitizer.AllowedCssProperties.Add("color");
            sanitizer.AllowedCssProperties.Add("background-color");
            return sanitizer;
        }

        /// <summary>Shared sanitizer for any HTML rendered via MarkupString outside notes
        /// themselves (e.g. AI-generated answers) — same allow-list as note bodies.</summary>
        public static string Sanitize(string html) => Sanitizer.Sanitize(html ?? "");

        // Matches hrefs the wiki-link autocomplete inserts: /notes/{guid}
        private static readonly Regex NoteLinkRegex =
            new(@"href\s*=\s*""/notes/([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})""",
                RegexOptions.Compiled);

        public static IReadOnlyList<Guid> ExtractNoteLinks(string? html)
        {
            if (string.IsNullOrEmpty(html)) return Array.Empty<Guid>();
            return NoteLinkRegex.Matches(html)
                .Select(m => Guid.Parse(m.Groups[1].Value))
                .Distinct()
                .ToList();
        }

        /// <summary>Additive sync: [[wiki-links]] found in the note body create missing
        /// LinkedNote rows. Never deletes — removing a link stays an explicit action,
        /// so manual links survive text edits.</summary>
        private static async Task SyncTextLinksAsync(ApplicationDbContext db, Note note, string userId)
        {
            var targets = ExtractNoteLinks(note.Description)
                .Where(g => g != note.Id)
                .ToList();
            if (targets.Count == 0) return;

            var owned = await db.Notes
                .Where(n => targets.Contains(n.Id) && n.UserId == userId)
                .Select(n => n.Id)
                .ToListAsync();

            var existing = await db.LinkedNotes
                .Where(l => l.SourceNoteId == note.Id || l.TargetNoteId == note.Id)
                .Select(l => l.SourceNoteId == note.Id ? l.TargetNoteId : l.SourceNoteId)
                .ToListAsync();
            var already = existing.ToHashSet();

            foreach (var targetId in owned.Where(t => !already.Contains(t)))
            {
                db.LinkedNotes.Add(new LinkedNote
                {
                    Id = Guid.NewGuid(),
                    SourceNoteId = note.Id,
                    TargetNoteId = targetId,
                    CreatedDateTime = DateTime.UtcNow
                });
            }
            await db.SaveChangesAsync();
        }

        public async Task<Note> CreateAsync(Note note)
        {
            note.UserId = await _currentUser.RequireUserIdAsync();
            note.Description = Sanitizer.Sanitize(note.Description ?? "");

            await using var db = await _factory.CreateDbContextAsync();
            db.Notes.Add(note);
            await db.SaveChangesAsync();
            await SyncTextLinksAsync(db, note, note.UserId);
            return note;
        }

        public async Task TogglePinAsync(Guid id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var note = await db.Notes.FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);
            if (note == null) return;
            note.IsPinned = !note.IsPinned;
            await db.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            var note = await db.Notes.FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);
            if (note == null) return;

            // Remove links where this note is the target (NoAction FK side)
            var targetLinks = await db.LinkedNotes
                .Where(l => l.TargetNoteId == id)
                .ToListAsync();
            db.LinkedNotes.RemoveRange(targetLinks);

            // Source-side links are cascade-deleted automatically
            db.Notes.Remove(note);
            await db.SaveChangesAsync();
        }

        public async Task<IEnumerable<Note>> GetAllAsync(string? search = null, Guid? categoryId = null)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            var q = db.Notes.AsNoTracking()
                .Include(n => n.Category)
                .Where(n => n.UserId == userId);
            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(n => n.Title.Contains(search) || n.Description.Contains(search));
            if (categoryId.HasValue)
                q = q.Where(n => n.CategoryId == categoryId.Value);
            return await q.OrderByDescending(n => n.CreatedDateTime).ToListAsync();
        }

        public async Task<Note?> GetAsync(Guid id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            return await db.Notes.AsNoTracking()
                .Include(n => n.Category)
                .Include(n => n.LinkedFrom).ThenInclude(l => l.TargetNote)
                .Include(n => n.LinkedTo).ThenInclude(l => l.SourceNote)
                .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);
        }

        public async Task<IEnumerable<Note>> GetConnectedNotesAsync(Guid noteId)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            var links = await db.LinkedNotes.AsNoTracking()
                .Include(l => l.SourceNote).ThenInclude(n => n!.Category)
                .Include(l => l.TargetNote).ThenInclude(n => n!.Category)
                .Where(l => (l.SourceNoteId == noteId || l.TargetNoteId == noteId)
                    && l.SourceNote!.UserId == userId)
                .ToListAsync();

            return links
                .Select(l => l.SourceNoteId == noteId ? l.TargetNote! : l.SourceNote!)
                .ToList();
        }

        public async Task<IEnumerable<Note>> GetAllExceptAsync(Guid excludeNoteId)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            return await db.Notes.AsNoTracking()
                .Include(n => n.Category)
                .Where(n => n.Id != excludeNoteId && n.UserId == userId)
                .OrderBy(n => n.Title)
                .ToListAsync();
        }

        public async Task<Note> UpdateAsync(Note note)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            var existing = await db.Notes.FirstOrDefaultAsync(n => n.Id == note.Id && n.UserId == userId);
            if (existing == null) return note;

            var sanitizedDescription = Sanitizer.Sanitize(note.Description ?? "");
            // ponytail: compare plain text, not raw HTML - Quill's load->getSemanticHTML()
            // round trip can re-serialize markup non-identically without a real content edit.
            // Ceiling: formatting-only edits won't flip WasEdited - acceptable, provenance is about content.
            if (existing.IsAiGenerated && HtmlText.ToPlainText(existing.Description) != HtmlText.ToPlainText(sanitizedDescription))
                existing.WasEdited = true;
            if (note.IsAiGenerated) existing.IsAiGenerated = true;

            existing.Title = note.Title;
            existing.Description = sanitizedDescription;
            existing.CategoryId = note.CategoryId;
            existing.IsPinned = note.IsPinned;
            existing.Color = note.Color;
            existing.Tags = note.Tags;
            existing.JobApplicationId = note.JobApplicationId;
            existing.IsFlashcard = note.IsFlashcard;
            existing.Summary = note.Summary;
            existing.RequireRecall = note.RequireRecall;
            existing.UpdatedDateTime = DateTime.UtcNow;
            await db.SaveChangesAsync();
            await SyncTextLinksAsync(db, existing, userId);
            return existing;
        }

        public async Task<IEnumerable<Note>> GetByApplicationAsync(int jobApplicationId)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            return await db.Notes.AsNoTracking()
                .Include(n => n.Category)
                .Where(n => n.JobApplicationId == jobApplicationId && n.UserId == userId)
                .OrderByDescending(n => n.CreatedDateTime)
                .ToListAsync();
        }
    }
}

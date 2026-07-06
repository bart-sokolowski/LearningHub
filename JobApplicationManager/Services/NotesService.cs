using Ganss.Xss;
using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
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

        public async Task<Note> CreateAsync(Note note)
        {
            note.UserId = await _currentUser.RequireUserIdAsync();
            note.Description = Sanitizer.Sanitize(note.Description ?? "");

            await using var db = await _factory.CreateDbContextAsync();
            db.Notes.Add(note);
            await db.SaveChangesAsync();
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

            existing.Title = note.Title;
            existing.Description = Sanitizer.Sanitize(note.Description ?? "");
            existing.CategoryId = note.CategoryId;
            existing.IsPinned = note.IsPinned;
            existing.Color = note.Color;
            existing.Tags = note.Tags;
            existing.JobApplicationId = note.JobApplicationId;
            existing.UpdatedDateTime = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return existing;
        }
    }
}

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
        private readonly ApplicationDbContext _db;

        public NotesService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<Note> CreateAsync(Note note)
        {
            _db.Notes.Add(note);
            await _db.SaveChangesAsync();
            return note;
        }

        public async Task DeleteAsync(Guid id)
        {
            // Remove links where this note is the target (NoAction FK side)
            var targetLinks = await _db.LinkedNotes
                .Where(l => l.TargetNoteId == id)
                .ToListAsync();
            _db.LinkedNotes.RemoveRange(targetLinks);

            var note = await _db.Notes.FindAsync(id);
            if (note == null) return;

            // Source-side links are cascade-deleted automatically
            _db.Notes.Remove(note);
            await _db.SaveChangesAsync();
        }

        public async Task<IEnumerable<Note>> GetAllAsync(string? search = null, Guid? categoryId = null)
        {
            var q = _db.Notes.Include(n => n.Category).AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(n => n.Title.Contains(search) || n.Description.Contains(search));
            if (categoryId.HasValue)
                q = q.Where(n => n.CategoryId == categoryId.Value);
            return await q.OrderByDescending(n => n.CreatedDateTime).ToListAsync();
        }

        public async Task<Note?> GetAsync(Guid id)
        {
            return await _db.Notes.Include(n => n.Category)
                .Include(n => n.LinkedFrom).ThenInclude(l => l.TargetNote)
                .Include(n => n.LinkedTo).ThenInclude(l => l.SourceNote)
                .FirstOrDefaultAsync(n => n.Id == id);
        }

        public async Task<IEnumerable<Note>> GetConnectedNotesAsync(Guid noteId)
        {
            var links = await _db.LinkedNotes
                .Include(l => l.SourceNote).ThenInclude(n => n!.Category)
                .Include(l => l.TargetNote).ThenInclude(n => n!.Category)
                .Where(l => l.SourceNoteId == noteId || l.TargetNoteId == noteId)
                .ToListAsync();

            return links
                .Select(l => l.SourceNoteId == noteId ? l.TargetNote! : l.SourceNote!)
                .ToList();
        }

        public async Task<IEnumerable<Note>> GetAllExceptAsync(Guid excludeNoteId)
        {
            return await _db.Notes
                .Include(n => n.Category)
                .Where(n => n.Id != excludeNoteId)
                .OrderBy(n => n.Title)
                .ToListAsync();
        }

        public async Task<Note> UpdateAsync(Note note)
        {
            _db.Notes.Update(note);
            await _db.SaveChangesAsync();
            return note;
        }
    }
}

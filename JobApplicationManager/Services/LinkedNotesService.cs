using JobApplicationManager.Data;
using JobApplicationManager.Models.LearningHub;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace JobApplicationManager.Services
{
    public class LinkedNotesService : ILinkedNotesService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentUserService _currentUser;

        public LinkedNotesService(IDbContextFactory<ApplicationDbContext> factory, ICurrentUserService currentUser)
        {
            _factory = factory;
            _currentUser = currentUser;
        }

        public async Task<LinkedNote> CreateAsync(LinkedNote linkedNote)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            // Both ends must belong to the current user
            var ownedCount = await db.Notes.CountAsync(n =>
                (n.Id == linkedNote.SourceNoteId || n.Id == linkedNote.TargetNoteId)
                && n.UserId == userId);
            if (ownedCount != 2) return linkedNote;

            db.LinkedNotes.Add(linkedNote);
            await db.SaveChangesAsync();
            return linkedNote;
        }

        public async Task DeleteAsync(Guid id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var ln = await db.LinkedNotes
                .FirstOrDefaultAsync(l => l.Id == id && l.SourceNote!.UserId == userId);
            if (ln == null) return;
            db.LinkedNotes.Remove(ln);
            await db.SaveChangesAsync();
        }

        public async Task<Dictionary<Guid, int>> GetLinkCountsAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            // One query: every link touching one of the user's notes; flatten + count
            // client-side (EF can't translate an inline array SelectMany to SQL).
            var pairs = await db.LinkedNotes.AsNoTracking()
                .Where(l => l.SourceNote!.UserId == userId)
                .Select(l => new { l.SourceNoteId, l.TargetNoteId })
                .ToListAsync();

            return pairs
                .SelectMany(p => new[] { p.SourceNoteId, p.TargetNoteId })
                .GroupBy(id => id)
                .ToDictionary(g => g.Key, g => g.Count());
        }

        public async Task<List<LinkedNote>> GetAllLinksAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            return await db.LinkedNotes.AsNoTracking()
                .Where(l => l.SourceNote!.UserId == userId)
                .ToListAsync();
        }

        public async Task<IEnumerable<LinkedNote>> GetByNoteAsync(Guid noteId)
        {
            await using var db = await _factory.CreateDbContextAsync();
            return await db.LinkedNotes.AsNoTracking()
                .Where(l => l.SourceNoteId == noteId || l.TargetNoteId == noteId)
                .Include(l => l.SourceNote)
                .Include(l => l.TargetNote)
                .ToListAsync();
        }
    }
}

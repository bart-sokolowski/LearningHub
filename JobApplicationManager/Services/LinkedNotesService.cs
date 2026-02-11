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
        private readonly ApplicationDbContext _db;

        public LinkedNotesService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<LinkedNote> CreateAsync(LinkedNote linkedNote)
        {
            _db.LinkedNotes.Add(linkedNote);
            await _db.SaveChangesAsync();
            return linkedNote;
        }

        public async Task DeleteAsync(Guid id)
        {
            var ln = await _db.LinkedNotes.FindAsync(id);
            if (ln == null) return;
            _db.LinkedNotes.Remove(ln);
            await _db.SaveChangesAsync();
        }

        public async Task<IEnumerable<LinkedNote>> GetByNoteAsync(Guid noteId)
        {
            return await _db.LinkedNotes
                .Where(l => l.SourceNoteId == noteId || l.TargetNoteId == noteId)
                .Include(l => l.SourceNote)
                .Include(l => l.TargetNote)
                .ToListAsync();
        }
    }
}
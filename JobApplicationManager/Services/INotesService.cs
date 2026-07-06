using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using JobApplicationManager.Models.LearningHub;

namespace JobApplicationManager.Services
{
    public interface INotesService
    {
        Task<Note?> GetAsync(Guid id);
        Task<IEnumerable<Note>> GetAllAsync(string? search = null, Guid? categoryId = null);
        Task<Note> CreateAsync(Note note);
        Task<Note> UpdateAsync(Note note);
        Task TogglePinAsync(Guid id);
        Task DeleteAsync(Guid id);
        Task<IEnumerable<Note>> GetConnectedNotesAsync(Guid noteId);
        Task<IEnumerable<Note>> GetAllExceptAsync(Guid excludeNoteId);
        Task<IEnumerable<Note>> GetByApplicationAsync(int jobApplicationId);
    }
}

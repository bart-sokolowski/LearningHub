using JobApplicationManager.Models.LearningHub;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace JobApplicationManager.Services
{
    public interface ILinkedNotesService
    {
        Task<LinkedNote> CreateAsync(LinkedNote linkedNote);
        Task DeleteAsync(Guid id);
        Task<IEnumerable<LinkedNote>> GetByNoteAsync(Guid noteId);
        Task<Dictionary<Guid, int>> GetLinkCountsAsync();
        Task<List<LinkedNote>> GetAllLinksAsync();
    }
}
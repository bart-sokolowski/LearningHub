using JobApplicationManager.Models.LearningHub;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace JobApplicationManager.Services
{
    public interface ICategoryService
    {
        Task<IEnumerable<Category>> GetAllAsync();
        Task<Category?> GetAsync(Guid id);
        Task<Category> CreateAsync(Category category);
        Task<Category> UpdateAsync(Category category);
        Task DeleteAsync(Guid id);
    }
}

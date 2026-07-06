using JobApplicationManager.Models.LearningHub;
using JobApplicationManager.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace JobApplicationManager.Services
{
    public class CategoryService : ICategoryService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentUserService _currentUser;

        public CategoryService(IDbContextFactory<ApplicationDbContext> factory, ICurrentUserService currentUser)
        {
            _factory = factory;
            _currentUser = currentUser;
        }

        public async Task<Category> CreateAsync(Category category)
        {
            category.UserId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            db.Categories.Add(category);
            await db.SaveChangesAsync();
            return category;
        }

        public async Task DeleteAsync(Guid id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            var c = await db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
            if (c == null) return;
            db.Categories.Remove(c);
            await db.SaveChangesAsync();
        }

        public async Task<IEnumerable<Category>> GetAllAsync()
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            return await db.Categories.AsNoTracking()
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.CreatedDateTime)
                .ToListAsync();
        }

        public async Task<Category?> GetAsync(Guid id)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();
            return await db.Categories.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
        }

        public async Task<Category> UpdateAsync(Category category)
        {
            var userId = await _currentUser.RequireUserIdAsync();
            await using var db = await _factory.CreateDbContextAsync();

            var existing = await db.Categories.FirstOrDefaultAsync(c => c.Id == category.Id && c.UserId == userId);
            if (existing == null) return category;

            existing.CategoryName = category.CategoryName;
            await db.SaveChangesAsync();
            return existing;
        }
    }
}

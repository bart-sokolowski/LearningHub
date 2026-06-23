using JobApplicationManager.Models;
using JobApplicationManager.Models.LearningHub;
using Microsoft.EntityFrameworkCore;

namespace JobApplicationManager.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<JobApplication> JobApplications => Set<JobApplication>();
        public DbSet<ApplicationUpdate> ApplicationUpdates => Set<ApplicationUpdate>();
        public DbSet<ScheduledEvent> ScheduledEvents => Set<ScheduledEvent>();
        public DbSet<Note> Notes => Set<Note>();
        public DbSet<Category> Categories => Set<Category>();
        public DbSet<LinkedNote> LinkedNotes => Set<LinkedNote>();


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Job Application entities
            modelBuilder.Entity<JobApplication>(entity =>
            {
                entity.HasKey(j => j.Id);
                entity.Property(j => j.CompanyName).IsRequired();
                entity.Property(j => j.AppliedDate).IsRequired();
                entity.Property(j => j.CreatedAt).IsRequired();
                entity.HasMany(j => j.Updates)
                    .WithOne(u => u.JobApplication)
                    .HasForeignKey(u => u.JobApplicationId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasMany(j => j.ScheduledEvents)
                    .WithOne(e => e.JobApplication)
                    .HasForeignKey(e => e.JobApplicationId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ApplicationUpdate>(entity =>
            {
                entity.HasKey(u => u.Id);
                entity.Property(u => u.Note).IsRequired();
                entity.Property(u => u.CreatedAt).IsRequired();
            });

            modelBuilder.Entity<ScheduledEvent>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.EventName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.ScheduledFor).IsRequired();
                entity.Property(e => e.MeetingUrl).HasMaxLength(500);
                entity.Property(e => e.Address).HasMaxLength(300);
                entity.Property(e => e.CreatedAt).IsRequired();
            });

            // Notes / Learning Hub entities
            modelBuilder.Entity<Category>(entity =>
            {
                entity.HasKey(c => c.Id);
                entity.Property(c => c.CategoryName).HasMaxLength(150).IsRequired();
                entity.Property(c => c.CreatedDateTime).IsRequired();
            });

            modelBuilder.Entity<Note>(entity =>
            {
                entity.HasKey(n => n.Id);
                entity.Property(n => n.Title).HasMaxLength(200).IsRequired();
                entity.Property(n => n.Description).IsRequired();
                entity.Property(n => n.CreatedDateTime).IsRequired();
                entity.HasOne(n => n.Category)
                    .WithMany(c => c.Notes)
                    .HasForeignKey(n => n.CategoryId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<LinkedNote>(entity =>
            {
                entity.HasKey(l => l.Id);
                entity.Property(l => l.CreatedDateTime).IsRequired();
                entity.HasOne(l => l.SourceNote)
                    .WithMany(n => n.LinkedFrom)
                    .HasForeignKey(l => l.SourceNoteId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(l => l.TargetNote)
                    .WithMany(n => n.LinkedTo)
                    .HasForeignKey(l => l.TargetNoteId)
                    .OnDelete(DeleteBehavior.NoAction);
            });
        }
    }
}

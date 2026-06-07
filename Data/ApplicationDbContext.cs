using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Models;

namespace TestCaseMS.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options) { }


        public DbSet<Document> Documents { get; set; }
        public DbSet<TestCaseRow> TestCaseRows { get; set; }
        public DbSet<Announcement> Announcements { get; set; }
        public DbSet<AnnouncementRead> AnnouncementReads { get; set; }
        public DbSet<Notification> Notifications { get; set; }


        // Test Case Management
        public DbSet<Project> Projects { get; set; }
        public DbSet<TestSuite> TestSuites { get; set; }
        public DbSet<TestCase> TestCases { get; set; }
        public DbSet<TestExecution> TestExecutions { get; set; }

        // QE Testing Management
        public DbSet<TestingTask> TestingTasks { get; set; }
        public DbSet<TestingProgress> TestingProgresses { get; set; }
        public DbSet<QEProject> QEProjects { get; set; }
        public DbSet<IssueLog> IssueLogs { get; set; }
        public DbSet<IssueLogScreen> IssueLogScreens { get; set; }
        public DbSet<IssueComment> IssueComments { get; set; }

        // Google Sheets Sync
        public DbSet<SheetSyncLog> SheetSyncLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);



            builder.Entity<Document>()
                .HasOne(d => d.UploadedBy)
                .WithMany(u => u.UploadedDocuments)
                .HasForeignKey(d => d.UploadedById)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Announcement>()
                .HasOne(a => a.CreatedBy)
                .WithMany(u => u.CreatedAnnouncements)
                .HasForeignKey(a => a.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<AnnouncementRead>()
                .HasOne(r => r.User)
                .WithMany(u => u.AnnouncementReads)
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Notification>()
                .HasOne(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Restrict);



            builder.Entity<Document>()
                .Property(d => d.Category)
                .HasConversion<string>();

            builder.Entity<Announcement>()
                .Property(a => a.Category)
                .HasConversion<string>();





            // Test Case Management
            builder.Entity<TestSuite>()
                .HasOne(ts => ts.Project)
                .WithMany(p => p.TestSuites)
                .HasForeignKey(ts => ts.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<TestCase>()
                .HasOne(tc => tc.TestSuite)
                .WithMany(ts => ts.TestCases)
                .HasForeignKey(tc => tc.TestSuiteId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<TestExecution>()
                .HasOne(te => te.TestCase)
                .WithMany(tc => tc.TestExecutions)
                .HasForeignKey(te => te.TestCaseId)
                .OnDelete(DeleteBehavior.Cascade);

            // QE Testing Management
            builder.Entity<TestingTask>()
                .HasOne(t => t.AssignedTo)
                .WithMany()
                .HasForeignKey(t => t.AssignedToId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TestingTask>()
                .HasOne(t => t.AssignedBy)
                .WithMany()
                .HasForeignKey(t => t.AssignedById)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TestingProgress>()
                .HasOne(p => p.TestingTask)
                .WithOne(t => t.Progress)
                .HasForeignKey<TestingProgress>(p => p.TestingTaskId)
                .OnDelete(DeleteBehavior.Cascade);

            // QEProject
            builder.Entity<QEProject>()
                .HasOne(p => p.CreatedBy)
                .WithMany()
                .HasForeignKey(p => p.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TestingTask>()
                .HasOne(t => t.QEProject)
                .WithMany(p => p.TestingTasks)
                .HasForeignKey(t => t.QEProjectId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<TestingTask>()
                .HasOne(t => t.PIC)
                .WithMany()
                .HasForeignKey(t => t.PICId)
                .OnDelete(DeleteBehavior.SetNull);

            // IssueLog
            builder.Entity<IssueLog>()
                .HasOne(i => i.TestingTask)
                .WithMany(t => t.IssueLogs)
                .HasForeignKey(i => i.TestingTaskId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<IssueLog>()
                .HasOne(i => i.ReportedBy)
                .WithMany()
                .HasForeignKey(i => i.ReportedById)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<IssueLog>()
                .HasOne(i => i.AssignedTo)
                .WithMany()
                .HasForeignKey(i => i.AssignedToId)
                .OnDelete(DeleteBehavior.SetNull);

            // IssueLogScreen
            builder.Entity<IssueLogScreen>()
                .HasOne(s => s.IssueLog)
                .WithMany(i => i.Screens)
                .HasForeignKey(s => s.IssueLogId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<IssueLogScreen>()
                .HasOne(s => s.UploadedBy)
                .WithMany()
                .HasForeignKey(s => s.UploadedById)
                .OnDelete(DeleteBehavior.Restrict);

            // IssueComment
            builder.Entity<IssueComment>()
                .HasOne(c => c.IssueLog)
                .WithMany(i => i.Comments)
                .HasForeignKey(c => c.IssueLogId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<IssueComment>()
                .HasOne(c => c.Author)
                .WithMany()
                .HasForeignKey(c => c.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}

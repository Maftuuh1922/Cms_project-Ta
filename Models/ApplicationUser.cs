using Microsoft.AspNetCore.Identity;

namespace TestCaseMS.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string FullName { get; set; } = string.Empty;
        public string? PhotoUrl { get; set; }
        public string Role { get; set; } = "Intern"; // Admin, Intern
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public bool IsActive { get; set; } = true;

        // Navigation
        public ICollection<InternTask>? AssignedTasks { get; set; }
        public ICollection<InternTask>? CreatedTasks { get; set; }
        public ICollection<TaskComment>? Comments { get; set; }
        public ICollection<Document>? UploadedDocuments { get; set; }
        public ICollection<Announcement>? CreatedAnnouncements { get; set; }
        public ICollection<AnnouncementRead>? AnnouncementReads { get; set; }
        public ICollection<Notification>? Notifications { get; set; }
    }
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models
{
    public enum AnnouncementCategory
    {
        Penting,
        Info,
        Reminder
    }

    public class Announcement
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Content { get; set; } = string.Empty;

        public AnnouncementCategory Category { get; set; } = AnnouncementCategory.Info;

        public bool IsArchived { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [Required]
        public string CreatedById { get; set; } = string.Empty;
        [ForeignKey("CreatedById")]
        public ApplicationUser? CreatedBy { get; set; }

        public ICollection<AnnouncementRead>? Reads { get; set; }
    }
}

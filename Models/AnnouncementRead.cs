using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models
{
    public class AnnouncementRead
    {
        public int Id { get; set; }

        public int AnnouncementId { get; set; }
        [ForeignKey("AnnouncementId")]
        public Announcement? Announcement { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;
        [ForeignKey("UserId")]
        public ApplicationUser? User { get; set; }

        public DateTime ReadAt { get; set; } = DateTime.Now;
    }
}

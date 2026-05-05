using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models
{
    public class TaskComment
    {
        public int Id { get; set; }

        public string Content { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // File attachment
        public string? AttachmentPath { get; set; }
        public string? FileName { get; set; }

        // Link
        public string? LinkUrl { get; set; }
        public string? LinkTitle { get; set; }

        public int TaskId { get; set; }
        [ForeignKey("TaskId")]
        public InternTask? Task { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;
        [ForeignKey("UserId")]
        public ApplicationUser? User { get; set; }
    }
}

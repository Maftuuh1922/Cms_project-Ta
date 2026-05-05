using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models
{
    public enum TaskStatus
    {
        Todo,
        OnProgress,
        NeedsReview,
        Revision,
        Done
    }

    public enum TaskPriority
    {
        Low,
        Medium,
        High
    }

    public class InternTask
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        public TaskPriority Priority { get; set; } = TaskPriority.Medium;

        public TaskStatus Status { get; set; } = TaskStatus.Todo;

        [Required]
        public DateTime Deadline { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public bool ReminderSent { get; set; } = false;

        public string? RevisionNote { get; set; }

        // Relations
        public string? AssignedToId { get; set; }
        [ForeignKey("AssignedToId")]
        public ApplicationUser? AssignedTo { get; set; }

        public string CreatedById { get; set; } = string.Empty;
        [ForeignKey("CreatedById")]
        public ApplicationUser? CreatedBy { get; set; }

        // New fields
        public string? Category { get; set; }          // Development / Testing / Dokumentasi
        public string? TechnicalInstructions { get; set; }
        public string? EstimatedDuration { get; set; } // e.g. "3 Hari"
        public string? ReferenceLink { get; set; }
        public string? GitHubUrl { get; set; } // For GitHub Repo or PR Tracking

        public ICollection<TaskComment> Comments { get; set; } = new List<TaskComment>();
    }
}

using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models;

public class TestingTask
{
    [Key]
    public int Id { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }
    public string? Instructions { get; set; }

    [Required]
    public string GoogleSheetsUrl { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string SubModuleCode { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string ParentModuleCode { get; set; } = string.Empty;

    public string? AssignedToId { get; set; } // Null = assigned to all interns
    [ForeignKey("AssignedToId")]
    public ApplicationUser? AssignedTo { get; set; }

    [Required]
    public string AssignedById { get; set; } = string.Empty;
    [ForeignKey("AssignedById")]
    public ApplicationUser AssignedBy { get; set; } = null!;

    public DateTime Deadline { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public bool IsActive { get; set; } = true;

    // -- PIC (Person In Charge dari sisi developer) --
    public string? PICId { get; set; }
    [ForeignKey("PICId")]
    public ApplicationUser? PIC { get; set; }

    /// <summary>Pending, ReadyToTest, InProgress, Done</summary>
    [StringLength(30)]
    public string ReadyStatus { get; set; } = "Pending";

    /// <summary>Kapan PIC menandai fitur ini siap ditest</summary>
    public DateTime? ReadyAt { get; set; }

    // One-to-one relation
    public TestingProgress? Progress { get; set; }

    // Issue logs
    public ICollection<IssueLog> IssueLogs { get; set; } = new List<IssueLog>();

    // Link to QEProject (optional - for project-based organization)
    public int? QEProjectId { get; set; }
    [ForeignKey("QEProjectId")]
    public QEProject? QEProject { get; set; }

    public string? GoogleDocsUrl { get; set; }

    // Test cases for this task
    public ICollection<TestCaseRow> TestCaseRows { get; set; } = new List<TestCaseRow>();
}

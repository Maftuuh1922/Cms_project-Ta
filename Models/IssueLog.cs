using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models;

public class IssueLog
{
    [Key]
    public int Id { get; set; }

    // -- Relasi ke modul yang sedang ditest --
    [Required]
    public int TestingTaskId { get; set; }
    [ForeignKey("TestingTaskId")]
    public TestingTask TestingTask { get; set; } = null!;

    // -- Detail Issue --
    [Required, StringLength(300)]
    public string Title { get; set; } = string.Empty;

    [StringLength(200)]
    public string? MenuName { get; set; }

    public string? Description { get; set; }

    public string? StepsToReproduce { get; set; }

    public string? ExpectedResult { get; set; }

    public string? ActualResult { get; set; }

    // -- Klasifikasi --
    /// <summary>Bug, Enhancement, Question, DataIssue, PerformanceIssue</summary>
    [StringLength(50)]
    public string IssueType { get; set; } = "Bug";

    /// <summary>Low, Medium, High, Critical</summary>
    [StringLength(20)]
    public string Priority { get; set; } = "Medium";

    /// <summary>Open, InProgress, ReadyForRetest, Resolved, Closed, Reopened</summary>
    [StringLength(30)]
    public string Status { get; set; } = "Open";

    // -- Orang yang terlibat --
    [Required]
    public string ReportedById { get; set; } = string.Empty;
    [ForeignKey("ReportedById")]
    public ApplicationUser ReportedBy { get; set; } = null!;

    /// <summary>PIC/developer yang harus memperbaiki</summary>
    public string? AssignedToId { get; set; }
    [ForeignKey("AssignedToId")]
    public ApplicationUser? AssignedTo { get; set; }

    // -- Timestamps --
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ResolvedAt { get; set; }
    public string? Resolution { get; set; }

    // -- Bukti Screenshot --
    public ICollection<IssueLogScreen> Screens { get; set; } = new List<IssueLogScreen>();

    // -- Komentar / diskusi --
    public ICollection<IssueComment> Comments { get; set; } = new List<IssueComment>();
}

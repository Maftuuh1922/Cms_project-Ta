using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models;

public class QEProject
{
    [Key]
    public int Id { get; set; }

    [Required, StringLength(200)]
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    [StringLength(200)]
    public string? Client { get; set; }

    /// <summary>Active, Completed, OnHold</summary>
    [StringLength(20)]
    public string Status { get; set; } = "Active";

    public DateTime StartDate { get; set; } = DateTime.Now;
    public DateTime Deadline { get; set; } = DateTime.Now.AddMonths(3);

    /// <summary>Google Drive folder URL containing all test documents for this project</summary>
    public string? DriveFolderUrl { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [Required]
    public string CreatedById { get; set; } = string.Empty;
    [ForeignKey("CreatedById")]
    public ApplicationUser CreatedBy { get; set; } = null!;

    // Navigation
    public ICollection<TestingTask> TestingTasks { get; set; } = new List<TestingTask>();
}

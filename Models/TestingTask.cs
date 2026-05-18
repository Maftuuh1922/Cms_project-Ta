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
    
    // One-to-one relation
    public TestingProgress? Progress { get; set; }
}

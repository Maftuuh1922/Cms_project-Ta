using System.ComponentModel.DataAnnotations;

namespace TestCaseMS.Models;

public class SpreadsheetFile
{
    public int Id { get; set; }
    
    [Required]
    public string FileName { get; set; } = string.Empty;
    
    [Required]
    public string FilePath { get; set; } = string.Empty;
    
    [Required]
    public string UploadedById { get; set; } = string.Empty;
    public ApplicationUser UploadedBy { get; set; } = null!;
    
    public string? AssignedToId { get; set; } // Null means assigned to all interns
    public ApplicationUser? AssignedTo { get; set; }
    
    public DateTime UploadedAt { get; set; } = DateTime.Now;
    
    public string? Description { get; set; }
    
    [StringLength(100)]
    public string? Category { get; set; } // Untuk mengkategorikan file (seperti folder)
}

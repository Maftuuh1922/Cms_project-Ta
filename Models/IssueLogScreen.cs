using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models;

public class IssueLogScreen
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int IssueLogId { get; set; }
    [ForeignKey("IssueLogId")]
    public IssueLog IssueLog { get; set; } = null!;

    /// <summary>Relative path e.g. /uploads/screens/xxx.png</summary>
    [Required]
    public string FilePath { get; set; } = string.Empty;

    [Required, StringLength(260)]
    public string OriginalFileName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Caption { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.Now;

    [Required]
    public string UploadedById { get; set; } = string.Empty;
    [ForeignKey("UploadedById")]
    public ApplicationUser UploadedBy { get; set; } = null!;
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models;

public class IssueComment
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int IssueLogId { get; set; }
    [ForeignKey("IssueLogId")]
    public IssueLog IssueLog { get; set; } = null!;

    [Required]
    public string AuthorId { get; set; } = string.Empty;
    [ForeignKey("AuthorId")]
    public ApplicationUser Author { get; set; } = null!;

    [Required]
    public string Message { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

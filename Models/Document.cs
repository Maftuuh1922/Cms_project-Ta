using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models
{
    public enum DocumentCategory
    {
        SOP,
        Panduan,
        Template,
        Laporan,
        Lainnya
    }

    public class Document
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;

        public DocumentCategory Category { get; set; } = DocumentCategory.Lainnya;

        public string? FilePath { get; set; } = string.Empty;

        // New fields for Data Center
        public string FolderName { get; set; } = string.Empty; 
        public string Type { get; set; } = "File"; // "File", "Link", "Folder"
        public string? LinkUrl { get; set; }

        public string OriginalFileName { get; set; } = string.Empty;

        public long FileSize { get; set; }

        public string Version { get; set; } = "1.0";

        public bool IsPublic { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [Required]
        public string UploadedById { get; set; } = string.Empty;
        [ForeignKey("UploadedById")]
        public ApplicationUser? UploadedBy { get; set; }
    }
}

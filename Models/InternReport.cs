using System.ComponentModel.DataAnnotations;

namespace TestCaseMS.Models;

public enum ReportType
{
    [Display(Name = "Laporan Harian")]
    LaporanHarian,
    [Display(Name = "Laporan Mingguan")]
    LaporanMingguan,
    [Display(Name = "Kendala")]
    Kendala
}

public class InternReport
{
    public int Id { get; set; }
    
    [Required]
    public string InternId { get; set; } = string.Empty;
    public ApplicationUser Intern { get; set; } = null!;
    
    public ReportType Type { get; set; }
    
    [Required]
    public string Title { get; set; } = string.Empty;
    
    [Required]
    public string Content { get; set; } = string.Empty;
    
    public DateTime SubmittedAt { get; set; } = DateTime.Now;
    
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
}

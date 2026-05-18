using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models;

public class TestingProgress
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    public int TestingTaskId { get; set; }
    [ForeignKey("TestingTaskId")]
    public TestingTask TestingTask { get; set; } = null!;
    
    [Required, StringLength(50)]
    public string SubModuleCode { get; set; } = string.Empty;
    
    public int TotalTestCase { get; set; }
    public int OkCount { get; set; }
    public int NotOkCount { get; set; }
    public int BelumDitestCount { get; set; }
    
    public double ProgressPercent { get; set; }
    
    public DateTime LastSyncAt { get; set; }
    public string? LastErrorMessage { get; set; }
}

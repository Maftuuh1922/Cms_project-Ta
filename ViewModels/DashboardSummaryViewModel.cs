namespace TestCaseMS.ViewModels;

public class DashboardSummaryViewModel
{
    public int TotalInterns { get; set; }
    public double AverageProgress { get; set; }
    public int TotalCompletedTasks { get; set; }
    public int UnreadReports { get; set; }
    
    public List<InternDashboardItemViewModel> Interns { get; set; } = new List<InternDashboardItemViewModel>();
}

public class InternDashboardItemViewModel
{
    public string InternId { get; set; } = string.Empty;
    public string InternName { get; set; } = string.Empty;
    public string? PhotoUrl { get; set; }
    public double ProgressPercentage { get; set; }
    public int CompletedTasks { get; set; }
    public int TotalTasks { get; set; }
    public int UnreadReports { get; set; }
    public bool IsActive { get; set; }
}

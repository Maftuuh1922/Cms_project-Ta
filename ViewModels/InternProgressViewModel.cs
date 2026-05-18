namespace TestCaseMS.ViewModels;

public class InternProgressViewModel
{
    public string InternId { get; set; } = string.Empty;
    public string InternName { get; set; } = string.Empty;
    public string? PhotoUrl { get; set; }
    public int CompletedTasks { get; set; }
    public int TotalTasks { get; set; }
    
    public double ProgressPercentage 
    {
        get 
        {
            if (TotalTasks == 0) return 0;
            return (double)CompletedTasks / TotalTasks * 100;
        }
    }
}

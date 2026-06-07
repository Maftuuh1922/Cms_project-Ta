using System.Collections.Generic;

namespace TestCaseMS.ViewModels;

public class TestingDashboardViewModel
{
    public List<ParentModuleProgress> ParentModules { get; set; } = new();
    public int TotalTestCase { get; set; }
    public int TotalOk { get; set; }
    public int TotalNotOk { get; set; }
    public int TotalBelum { get; set; }
    public double OverallProgress { get; set; }
    public int TotalBugCount { get; set; }
}

public class ParentModuleProgress
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double ProgressPercent { get; set; }
    public int TotalTestCase { get; set; }
    public int OkCount { get; set; }
    public int BugCount { get; set; }
    public List<SubModuleProgress> SubModules { get; set; } = new();
}

public class SubModuleProgress
{
    public string Code { get; set; } = string.Empty;
    public double ProgressPercent { get; set; }
    public int TotalTestCase { get; set; }
    public int OkCount { get; set; }
    public int NotOkCount { get; set; }
    public int BelumCount { get; set; }
    public int BugCount { get; set; }
}

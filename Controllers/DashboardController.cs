using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.ViewModels;

namespace TestCaseMS.Controllers;

[Authorize(Roles = "Admin")]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public DashboardController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? searchString, string? sortOrder)
    {
        var internsQuery = _userManager.Users.Where(u => u.Role == "Intern");
        
        if (!string.IsNullOrEmpty(searchString))
        {
            internsQuery = internsQuery.Where(u => 
                (u.FullName != null && u.FullName.Contains(searchString)) || 
                (u.UserName != null && u.UserName.Contains(searchString)));
        }

        var interns = await internsQuery.ToListAsync();
        
        var internIds = interns.Select(i => i.Id).ToList();

        var tasks = await _context.TestingTasks
            .Include(t => t.Progress)
            .Where(t => t.AssignedToId != null && internIds.Contains(t.AssignedToId))
            .ToListAsync();
            

        var summary = new DashboardSummaryViewModel
        {
            TotalInterns = interns.Count,
            TotalCompletedTasks = tasks.Count(t => t.Progress != null && t.Progress.ProgressPercent >= 100),
            Interns = interns.Select(i => {
                var userTasks = tasks.Where(t => t.AssignedToId == i.Id).ToList();
                var completedUserTasks = userTasks.Count(t => t.Progress != null && t.Progress.ProgressPercent >= 100);
                var totalUserTasks = userTasks.Count;

                return new InternDashboardItemViewModel
                {
                    InternId = i.Id,
                    InternName = string.IsNullOrEmpty(i.FullName) ? i.UserName! : i.FullName,
                    PhotoUrl = i.PhotoUrl,
                    TotalTasks = totalUserTasks,
                    CompletedTasks = completedUserTasks,
                    ProgressPercentage = totalUserTasks == 0 ? 0 : (double)completedUserTasks / totalUserTasks * 100,
                    IsActive = i.IsActive
                };
            }).ToList()
        };

        if (summary.Interns.Any())
        {
            summary.AverageProgress = summary.Interns.Average(i => i.ProgressPercentage);
        }

        ViewBag.CurrentSort = sortOrder;
        ViewBag.NameSortParm = String.IsNullOrEmpty(sortOrder) ? "name_desc" : "";
        ViewBag.ProgressSortParm = sortOrder == "Progress" ? "progress_desc" : "Progress";

        switch (sortOrder)
        {
            case "name_desc":
                summary.Interns = summary.Interns.OrderByDescending(s => s.InternName).ToList();
                break;
            case "Progress":
                summary.Interns = summary.Interns.OrderBy(s => s.ProgressPercentage).ToList();
                break;
            case "progress_desc":
                summary.Interns = summary.Interns.OrderByDescending(s => s.ProgressPercentage).ToList();
                break;
            default:
                summary.Interns = summary.Interns.OrderBy(s => s.InternName).ToList();
                break;
        }

        ViewBag.SearchString = searchString;

        return View(summary);
    }

    public async Task<IActionResult> AllProgress(string? searchString, int? minProgress, int? maxProgress)
    {
        var internsQuery = _userManager.Users.Where(u => u.Role == "Intern");
        
        if (!string.IsNullOrEmpty(searchString))
        {
            internsQuery = internsQuery.Where(u => 
                (u.FullName != null && u.FullName.Contains(searchString)) || 
                (u.UserName != null && u.UserName.Contains(searchString)));
        }

        var interns = await internsQuery.ToListAsync();
        var internIds = interns.Select(i => i.Id).ToList();

        var tasks = await _context.TestingTasks
            .Include(t => t.Progress)
            .Where(t => t.AssignedToId != null && internIds.Contains(t.AssignedToId))
            .ToListAsync();

        var progressList = interns.Select(i => {
            var userTasks = tasks.Where(t => t.AssignedToId == i.Id).ToList();
            var completed = userTasks.Count(t => t.Progress != null && t.Progress.ProgressPercent >= 100);
            return new InternProgressViewModel
            {
                InternId = i.Id,
                InternName = string.IsNullOrEmpty(i.FullName) ? i.UserName! : i.FullName,
                PhotoUrl = i.PhotoUrl,
                CompletedTasks = completed,
                TotalTasks = userTasks.Count
            };
        }).ToList();

        if (minProgress.HasValue)
        {
            progressList = progressList.Where(p => p.ProgressPercentage >= minProgress.Value).ToList();
        }
        
        if (maxProgress.HasValue)
        {
            progressList = progressList.Where(p => p.ProgressPercentage <= maxProgress.Value).ToList();
        }

        ViewBag.SearchString = searchString;
        ViewBag.MinProgress = minProgress;
        ViewBag.MaxProgress = maxProgress;

        return View(progressList.OrderBy(p => p.InternName).ToList());
    }
}

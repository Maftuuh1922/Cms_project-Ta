using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;

namespace TestCaseMS.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public HomeController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Dashboard");
        return Redirect("/Identity/Account/Login");
    }

    [Authorize]
    public async Task<IActionResult> Dashboard()
    {
        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole("Admin");

        IQueryable<TestingTask> tasksQuery = isAdmin
            ? _db.TestingTasks.Include(t => t.Progress).Where(t => t.ReadyStatus != "Pending")
            : _db.TestingTasks.Include(t => t.Progress).Where(t => t.ReadyStatus != "Pending" && (t.AssignedToId == userId || t.AssignedToId == null));

        var tasks = await tasksQuery.ToListAsync();

        ViewBag.TodoCount = tasks.Count(t => t.Progress == null || t.Progress.ProgressPercent == 0);
        ViewBag.OnProgressCount = tasks.Count(t => t.Progress != null && t.Progress.ProgressPercent > 0 && t.Progress.ProgressPercent < 100);
        ViewBag.DoneCount = tasks.Count(t => t.Progress != null && t.Progress.ProgressPercent >= 100);
        ViewBag.NeedsReviewCount = 0;
        ViewBag.RevisionCount = 0;

        ViewBag.UnreadNotifications = await _db.Notifications
            .CountAsync(n => n.UserId == userId && !n.IsRead);

        ViewBag.RecentTasks = tasks.OrderByDescending(t => t.CreatedAt).Take(5).ToList();

        ViewBag.UpcomingDeadlines = tasks
            .Where(t => (t.Progress == null || t.Progress.ProgressPercent < 100) && t.Deadline >= DateTime.Today)
            .OrderBy(t => t.Deadline)
            .Take(5)
            .ToList();

        if (isAdmin)
        {
            ViewBag.TotalInterns = await _db.Users.CountAsync(u => u.Role == "Intern" && u.IsActive);
            ViewBag.TotalDocuments = await _db.Documents.CountAsync();
            ViewBag.ActiveAnnouncements = await _db.Announcements.CountAsync(a => !a.IsArchived);
            ViewBag.TasksNeedingReview = new List<TestingTask>(); // Hide Review since it's testing focus
        }
        else
        {
            var user = await _userManager.GetUserAsync(User);
            ViewBag.UserFullName = user?.FullName ?? User.Identity?.Name;
            ViewBag.UnreadAnnouncements = await _db.Announcements
                .CountAsync(a => !a.IsArchived && !_db.AnnouncementReads.Any(r => r.AnnouncementId == a.Id && r.UserId == userId));
            ViewBag.NearestDeadline = tasks
                .Where(t => (t.Progress == null || t.Progress.ProgressPercent < 100) && t.Deadline >= DateTime.Today)
                .OrderBy(t => t.Deadline)
                .FirstOrDefault();
        }

        return View();
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}

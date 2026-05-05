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

        IQueryable<InternTask> tasksQuery = isAdmin
            ? _db.Tasks
            : _db.Tasks.Where(t => t.AssignedToId == userId);

        var tasks = await tasksQuery.ToListAsync();

        ViewBag.TodoCount = tasks.Count(t => t.Status == Models.TaskStatus.Todo);
        ViewBag.OnProgressCount = tasks.Count(t => t.Status == Models.TaskStatus.OnProgress);
        ViewBag.DoneCount = tasks.Count(t => t.Status == Models.TaskStatus.Done);
        ViewBag.NeedsReviewCount = tasks.Count(t => t.Status == Models.TaskStatus.NeedsReview);
        ViewBag.RevisionCount = tasks.Count(t => t.Status == Models.TaskStatus.Revision);

        ViewBag.UnreadNotifications = await _db.Notifications
            .CountAsync(n => n.UserId == userId && !n.IsRead);

        ViewBag.RecentTasks = await tasksQuery
            .Include(t => t.AssignedTo)
            .OrderByDescending(t => t.CreatedAt)
            .Take(5)
            .ToListAsync();

        ViewBag.UpcomingDeadlines = await tasksQuery
            .Include(t => t.AssignedTo)
            .Where(t => t.Status != Models.TaskStatus.Done && t.Deadline >= DateTime.Today)
            .OrderBy(t => t.Deadline)
            .Take(5)
            .ToListAsync();

        if (isAdmin)
        {
            ViewBag.TotalInterns = await _db.Users.CountAsync(u => u.Role == "Intern" && u.IsActive);
            ViewBag.TotalDocuments = await _db.Documents.CountAsync();
            ViewBag.ActiveAnnouncements = await _db.Announcements.CountAsync(a => !a.IsArchived);
            ViewBag.TasksNeedingReview = await _db.Tasks
                .Include(t => t.AssignedTo)
                .Where(t => t.Status == Models.TaskStatus.NeedsReview)
                .OrderByDescending(t => t.CreatedAt)
                .Take(5)
                .ToListAsync();
        }
        else
        {
            var user = await _userManager.GetUserAsync(User);
            ViewBag.UserFullName = user?.FullName ?? User.Identity?.Name;
            ViewBag.UnreadAnnouncements = await _db.Announcements
                .CountAsync(a => !a.IsArchived && !_db.AnnouncementReads.Any(r => r.AnnouncementId == a.Id && r.UserId == userId));
            ViewBag.NearestDeadline = await _db.Tasks
                .Where(t => t.AssignedToId == userId && t.Status != Models.TaskStatus.Done && t.Deadline >= DateTime.Today)
                .OrderBy(t => t.Deadline)
                .FirstOrDefaultAsync();
        }

        return View();
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}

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
        {
            if (User.IsInRole("Tester") || User.IsInRole("Intern"))
                return RedirectToAction("Index", "IssueLog");
            return RedirectToAction("Dashboard");
        }
        return Redirect("/Identity/Account/Login");
    }

    [Authorize]
    public async Task<IActionResult> Dashboard()
    {
        var user = await _userManager.GetUserAsync(User);
        var userId = user?.Id;
        var isAdmin = User.IsInRole("Admin");
        var isPic = User.IsInRole("PIC");

        IQueryable<IssueLog> bugsQuery = _db.IssueLogs.Where(i => i.IssueType == "Bug");

        if (isPic && !isAdmin)
        {
            bugsQuery = bugsQuery.Where(i => i.AssignedToId == userId);
        }

        var totalBugs = await bugsQuery.CountAsync();
        var closedBugs = await bugsQuery.CountAsync(i => i.Status == "Closed" || i.Status == "Resolved");
        var pendingPIC = await bugsQuery.CountAsync(i => i.Status == "Open" || i.Status == "InProgress" || i.Status == "Reopened");
        var pendingTester = await bugsQuery.CountAsync(i => i.Status == "ReadyForRetest");
        var balance = pendingPIC + pendingTester; // Active bugs

        List<(string Name, int Count)> testerStats = new();
        List<(string Name, int Count)> picStats = new();
        List<IssueLog> myActiveBugs = new();

        if (isAdmin)
        {
            // List pending per Tim Tester (Pengaju Issue)
            var testerStatsQuery = await _db.IssueLogs
                .Include(i => i.ReportedBy)
                .Where(i => i.Status != "Closed" && i.Status != "Resolved" && i.IssueType == "Bug")
                .GroupBy(i => new { i.ReportedById, Name = i.ReportedBy.FullName ?? i.ReportedBy.UserName })
                .Select(g => new { Name = g.Key.Name, Count = g.Count() })
                .ToListAsync();

            testerStats = testerStatsQuery.Select(t => (t.Name, t.Count)).ToList();

            // List pending per Tim PIC (Penerima Assignee)
            var picStatsQuery = await _db.IssueLogs
                .Include(i => i.AssignedTo)
                .Where(i => (i.Status == "Open" || i.Status == "InProgress" || i.Status == "Reopened") && i.AssignedToId != null && i.IssueType == "Bug")
                .GroupBy(i => new { i.AssignedToId, Name = i.AssignedTo!.FullName ?? i.AssignedTo.UserName })
                .Select(g => new { Name = g.Key.Name, Count = g.Count() })
                .ToListAsync();

            picStats = picStatsQuery.Select(p => (p.Name, p.Count)).ToList();
        }
        else if (isPic)
        {
            // List pending per Tim Tester (yang melaporkan bug ke PIC ini)
            var testerStatsQuery = await _db.IssueLogs
                .Include(i => i.ReportedBy)
                .Where(i => i.Status != "Closed" && i.Status != "Resolved" && i.IssueType == "Bug" && i.AssignedToId == userId)
                .GroupBy(i => new { i.ReportedById, Name = i.ReportedBy.FullName ?? i.ReportedBy.UserName })
                .Select(g => new { Name = g.Key.Name, Count = g.Count() })
                .ToListAsync();

            testerStats = testerStatsQuery.Select(t => (t.Name, t.Count)).ToList();

            // PIC's own active bugs list
            myActiveBugs = await _db.IssueLogs
                .Include(i => i.TestingTask)
                .Include(i => i.ReportedBy)
                .Where(i => i.AssignedToId == userId && i.Status != "Closed" && i.Status != "Resolved" && i.IssueType == "Bug")
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync();
        }

        if (isAdmin)
        {
            // Recent 5 bugs across the whole system
            var recentBugs = await _db.IssueLogs
                .Include(i => i.ReportedBy)
                .Include(i => i.AssignedTo)
                .Include(i => i.TestingTask)
                .Where(i => i.IssueType == "Bug")
                .OrderByDescending(i => i.CreatedAt)
                .Take(5)
                .ToListAsync();
            ViewBag.RecentBugs = recentBugs;
            ViewBag.CriticalBugs = await _db.IssueLogs
                .CountAsync(i => i.IssueType == "Bug" && i.Priority == "Critical" && i.Status != "Closed" && i.Status != "Resolved");
        }

        ViewBag.TotalBugs = totalBugs;
        ViewBag.ClosedBugs = closedBugs;
        ViewBag.PendingPIC = pendingPIC;
        ViewBag.PendingTester = pendingTester;
        ViewBag.Balance = balance;
        ViewBag.TesterStats = testerStats;
        ViewBag.PicStats = picStats;
        ViewBag.IsAdmin = isAdmin;
        ViewBag.IsPic = isPic;
        ViewBag.MyActiveBugs = myActiveBugs;

        return View();
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}

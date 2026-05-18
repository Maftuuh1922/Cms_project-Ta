using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.Services;

namespace TestCaseMS.Controllers;

[Authorize]
public class IssueLogController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly NotificationService _notif;
    private readonly IWebHostEnvironment _env;

    public IssueLogController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        NotificationService notif,
        IWebHostEnvironment env)
    {
        _db = db;
        _userManager = userManager;
        _notif = notif;
        _env = env;
    }

    // ── ISSUE LIST per Task ────────────────────────────────────────────────
    public async Task<IActionResult> Index(int taskId)
    {
        var task = await _db.TestingTasks
            .Include(t => t.AssignedTo)
            .Include(t => t.PIC)
            .FirstOrDefaultAsync(t => t.Id == taskId);

        if (task == null) return NotFound();

        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole("Admin");
        if (!isAdmin && task.AssignedToId != userId && task.PICId != userId)
            return Forbid();

        var issues = await _db.IssueLogs
            .Include(i => i.ReportedBy)
            .Include(i => i.AssignedTo)
            .Include(i => i.Screens)
            .Where(i => i.TestingTaskId == taskId)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync();

        ViewBag.Task = task;
        ViewBag.IsAdmin = isAdmin;
        ViewBag.UserId = userId;
        return View(issues);
    }

    // ── DETAIL ─────────────────────────────────────────────────────────────
    public async Task<IActionResult> Detail(int id)
    {
        var issue = await _db.IssueLogs
            .Include(i => i.TestingTask).ThenInclude(t => t.AssignedTo)
            .Include(i => i.TestingTask).ThenInclude(t => t.PIC)
            .Include(i => i.ReportedBy)
            .Include(i => i.AssignedTo)
            .Include(i => i.Screens).ThenInclude(s => s.UploadedBy)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (issue == null) return NotFound();

        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole("Admin");
        if (!isAdmin && issue.TestingTask.AssignedToId != userId && issue.TestingTask.PICId != userId && issue.ReportedById != userId)
            return Forbid();

        ViewBag.IsAdmin = isAdmin;
        ViewBag.UserId = userId;
        ViewBag.Users = await _db.Users.Where(u => u.IsActive).OrderBy(u => u.FullName).ToListAsync();
        return View(issue);
    }

    // ── CREATE ─────────────────────────────────────────────────────────────
    public async Task<IActionResult> Create(int taskId)
    {
        var task = await _db.TestingTasks.Include(t => t.PIC).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return NotFound();

        ViewBag.Task = task;
        ViewBag.Users = await _db.Users.Where(u => u.IsActive).OrderBy(u => u.FullName).ToListAsync();
        return View(new IssueLog { TestingTaskId = taskId, AssignedToId = task.PICId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(IssueLog model, List<IFormFile>? screens)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        ModelState.Remove(nameof(model.ReportedBy));
        ModelState.Remove(nameof(model.ReportedById));
        ModelState.Remove(nameof(model.TestingTask));
        ModelState.Remove(nameof(model.AssignedTo));
        ModelState.Remove(nameof(model.Screens));

        if (!ModelState.IsValid)
        {
            var task = await _db.TestingTasks.Include(t => t.PIC).FirstOrDefaultAsync(t => t.Id == model.TestingTaskId);
            ViewBag.Task = task;
            ViewBag.Users = await _db.Users.Where(u => u.IsActive).OrderBy(u => u.FullName).ToListAsync();
            return View(model);
        }

        model.ReportedById = user.Id;
        model.CreatedAt = DateTime.Now;

        _db.IssueLogs.Add(model);
        await _db.SaveChangesAsync();

        // Upload screenshots
        await SaveScreensAsync(model.Id, screens, user.Id);

        // Update task status to InProgress if it was ReadyToTest
        var testTask = await _db.TestingTasks.FindAsync(model.TestingTaskId);
        if (testTask != null && testTask.ReadyStatus == "ReadyToTest")
        {
            testTask.ReadyStatus = "InProgress";
            await _db.SaveChangesAsync();
        }

        // Notify PIC that a new issue was reported
        if (!string.IsNullOrEmpty(testTask?.PICId) && testTask.PICId != user.Id)
        {
            await _notif.CreateAsync(
                testTask.PICId,
                $"Issue baru dilaporkan: [{model.Priority}] {model.Title} ({testTask.SubModuleCode})",
                $"/IssueLog/Detail/{model.Id}"
            );
        }

        TempData["Success"] = "Issue berhasil dicatat.";
        return RedirectToAction(nameof(Index), new { taskId = model.TestingTaskId });
    }

    // ── UPDATE STATUS ──────────────────────────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, string status, string? resolution)
    {
        var issue = await _db.IssueLogs.Include(i => i.TestingTask).FirstOrDefaultAsync(i => i.Id == id);
        if (issue == null) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var oldStatus = issue.Status;
        issue.Status = status;

        if (status == "Resolved" || status == "Closed")
        {
            issue.ResolvedAt = DateTime.Now;
            issue.Resolution = resolution;
        }
        else if (status == "Reopened")
        {
            issue.ResolvedAt = null;
            issue.Resolution = null;
        }

        await _db.SaveChangesAsync();

        // Notify reporter when resolved
        if ((status == "Resolved" || status == "Closed") && issue.ReportedById != user.Id)
        {
            await _notif.CreateAsync(
                issue.ReportedById,
                $"Issue '{issue.Title}' telah {(status == "Resolved" ? "diselesaikan" : "ditutup")} oleh {user.FullName ?? user.UserName}",
                $"/IssueLog/Detail/{issue.Id}"
            );
        }

        // Notify assigned person when reopened
        if (status == "Reopened" && !string.IsNullOrEmpty(issue.AssignedToId) && issue.AssignedToId != user.Id)
        {
            await _notif.CreateAsync(
                issue.AssignedToId,
                $"Issue '{issue.Title}' dibuka kembali (Reopened) oleh {user.FullName ?? user.UserName}",
                $"/IssueLog/Detail/{issue.Id}"
            );
        }

        TempData["Success"] = $"Status berhasil diubah ke {status}.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── ASSIGN ISSUE ───────────────────────────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignIssue(int id, string? assignedToId)
    {
        var issue = await _db.IssueLogs.FindAsync(id);
        if (issue == null) return NotFound();

        var prevAssignee = issue.AssignedToId;
        issue.AssignedToId = string.IsNullOrEmpty(assignedToId) ? null : assignedToId;
        await _db.SaveChangesAsync();

        var currentUser = await _userManager.GetUserAsync(User);

        // Notify new assignee
        if (!string.IsNullOrEmpty(issue.AssignedToId) && issue.AssignedToId != currentUser?.Id)
        {
            await _notif.CreateAsync(
                issue.AssignedToId,
                $"Issue diassign ke Anda: [{issue.Priority}] {issue.Title}",
                $"/IssueLog/Detail/{issue.Id}"
            );
        }

        TempData["Success"] = "Issue berhasil diassign.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── ADD SCREEN ─────────────────────────────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddScreen(int issueId, List<IFormFile> screens, string? caption)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var issue = await _db.IssueLogs.FindAsync(issueId);
        if (issue == null) return NotFound();

        await SaveScreensAsync(issueId, screens, user.Id, caption);

        TempData["Success"] = $"{screens.Count} screenshot berhasil ditambahkan.";
        return RedirectToAction(nameof(Detail), new { id = issueId });
    }

    // ── DELETE SCREEN ──────────────────────────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteScreen(int screenId)
    {
        var screen = await _db.IssueLogScreens.FindAsync(screenId);
        if (screen == null) return NotFound();

        var issueId = screen.IssueLogId;

        // Delete physical file
        var fullPath = Path.Combine(_env.WebRootPath, screen.FilePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);

        _db.IssueLogScreens.Remove(screen);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Screenshot berhasil dihapus.";
        return RedirectToAction(nameof(Detail), new { id = issueId });
    }

    // ── MARK READY TO TEST (PIC action) ───────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkReady(int taskId)
    {
        var task = await _db.TestingTasks.Include(t => t.AssignedTo).FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        task.ReadyStatus = "ReadyToTest";
        task.ReadyAt = DateTime.Now;
        await _db.SaveChangesAsync();

        // Notify assigned intern(s)
        if (!string.IsNullOrEmpty(task.AssignedToId) && task.AssignedToId != user.Id)
        {
            await _notif.CreateAsync(
                task.AssignedToId,
                $"Fitur '{task.SubModuleCode} — {task.Title}' sudah SIAP DITEST oleh {user.FullName ?? user.UserName}",
                $"/MyTask/Detail/{task.Id}"
            );
        }

        TempData["Success"] = $"Fitur '{task.SubModuleCode}' ditandai Siap Ditest. Notifikasi dikirim ke intern.";
        return RedirectToAction("Detail", "TestingTask", new { id = taskId });
    }

    // ── HELPER: Save Screens ───────────────────────────────────────────────
    private async Task SaveScreensAsync(int issueId, List<IFormFile>? files, string uploadedById, string? caption = null)
    {
        if (files == null || files.Count == 0) return;

        var folder = Path.Combine(_env.WebRootPath, "uploads", "screens");
        Directory.CreateDirectory(folder);

        var allowed = new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp" };

        foreach (var file in files)
        {
            if (file.Length == 0) continue;
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowed.Contains(ext)) continue;
            if (file.Length > 20 * 1024 * 1024) continue; // max 20MB per file

            var uniqueName = $"{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(folder, uniqueName);
            using var stream = new FileStream(filePath, FileMode.Create);
            await file.CopyToAsync(stream);

            var screen = new IssueLogScreen
            {
                IssueLogId = issueId,
                FilePath = "/uploads/screens/" + uniqueName,
                OriginalFileName = file.FileName,
                Caption = caption,
                UploadedById = uploadedById,
                UploadedAt = DateTime.Now
            };
            _db.IssueLogScreens.Add(screen);
        }

        await _db.SaveChangesAsync();
    }
}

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

    // ── ISSUE LIST (Daftar Log Temuan Bug) ──────────────────────────────────
    public async Task<IActionResult> Index(int? taskId, string? status, string? priority, string? search)
    {
        var userId = _userManager.GetUserId(User);
        var isAdmin = User.IsInRole("Admin");
        var isPic = User.IsInRole("PIC");

        var query = _db.IssueLogs
            .Include(i => i.ReportedBy)
            .Include(i => i.AssignedTo)
            .Include(i => i.TestingTask)
            .Include(i => i.Screens)
            .AsQueryable();

        if (!isAdmin && !isPic)
        {
            query = query.Where(i => i.ReportedById == userId);
        }

        if (taskId.HasValue)
        {
            query = query.Where(i => i.TestingTaskId == taskId.Value);
            ViewBag.Task = await _db.TestingTasks.FindAsync(taskId.Value);
        }

        if (!string.IsNullOrEmpty(status))
        {
            query = query.Where(i => i.Status == status);
        }

        if (!string.IsNullOrEmpty(priority))
        {
            query = query.Where(i => i.Priority == priority);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(i => i.Title.Contains(search) || 
                                     (i.Description != null && i.Description.Contains(search)) || 
                                     i.TestingTask.SubModuleCode.Contains(search) ||
                                     i.TestingTask.Title.Contains(search));
        }

        var issues = await query.OrderByDescending(i => i.CreatedAt).ToListAsync();

        ViewBag.TaskId = taskId;
        ViewBag.Status = status;
        ViewBag.Priority = priority;
        ViewBag.Search = search;
        ViewBag.UserId = _userManager.GetUserId(User)!;
        ViewBag.IsAdmin = isAdmin;
        ViewBag.IsPic = isPic;

        // Summary stats for admin monitoring
        if (isAdmin)
        {
            var allIssues = _db.IssueLogs.AsQueryable();
            ViewBag.TotalBugs = await allIssues.CountAsync();
            ViewBag.OpenBugs = await allIssues.CountAsync(i => i.Status == "Open");
            ViewBag.InProgressBugs = await allIssues.CountAsync(i => i.Status == "InProgress" || i.Status == "ReadyForRetest");
            ViewBag.ResolvedBugs = await allIssues.CountAsync(i => i.Status == "Resolved" || i.Status == "Closed");
            ViewBag.CriticalBugs = await allIssues.CountAsync(i => i.Priority == "Critical" && i.Status != "Closed" && i.Status != "Resolved");
        }

        return View(issues);
    }

    // ── LAMPIRAN SCREENSHOT LOG ─────────────────────────────────────────────
    public async Task<IActionResult> Screenshots()
    {
        var userId = _userManager.GetUserId(User);
        var isAdmin = User.IsInRole("Admin");
        var isPic = User.IsInRole("PIC");

        var query = _db.IssueLogScreens
            .Include(s => s.IssueLog).ThenInclude(i => i.TestingTask)
            .Include(s => s.UploadedBy)
            .AsQueryable();

        if (!isAdmin && !isPic)
        {
            query = query.Where(s => s.IssueLog.ReportedById == userId);
        }

        var screens = await query.OrderByDescending(s => s.UploadedAt).ToListAsync();
        return View(screens);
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
            .Include(i => i.Comments).ThenInclude(c => c.Author)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (issue == null) return NotFound();

        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole("Admin");
        var isPic = User.IsInRole("PIC");
        if (!isAdmin && !isPic && issue.TestingTask.AssignedToId != userId && issue.TestingTask.PICId != userId && issue.ReportedById != userId && issue.AssignedToId != userId)
            return Forbid();

        ViewBag.IsAdmin = isAdmin;
        ViewBag.IsPic = isPic;
        ViewBag.UserId = userId;
        ViewBag.Users = await _db.Users.Where(u => u.IsActive).OrderBy(u => u.FullName).ToListAsync();
        return View(issue);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int issueId, string message)
    {
        if (User.IsInRole("Admin"))
        {
            return Forbid();
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { success = false, message = "Tanggapan tidak boleh kosong." });
            }
            TempData["Error"] = "Tanggapan tidak boleh kosong.";
            return RedirectToAction(nameof(Detail), new { id = issueId });
        }

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var issue = await _db.IssueLogs.Include(i => i.TestingTask).FirstOrDefaultAsync(i => i.Id == issueId);
        if (issue == null) return NotFound();

        var comment = new IssueComment
        {
            IssueLogId = issueId,
            AuthorId = user.Id,
            Message = message.Trim(),
            CreatedAt = DateTime.Now
        };

        _db.IssueComments.Add(comment);
        await _db.SaveChangesAsync();

        var notifyUserId = "";
        if (user.Id == issue.ReportedById)
        {
            notifyUserId = issue.AssignedToId ?? issue.TestingTask?.PICId;
        }
        else
        {
            notifyUserId = issue.ReportedById;
        }

        if (!string.IsNullOrEmpty(notifyUserId) && notifyUserId != user.Id)
        {
            await _notif.CreateAsync(
                notifyUserId,
                $"{user.FullName ?? user.UserName} menanggapi laporan bug '{issue.Title}'",
                $"/IssueLog/Detail/{issue.Id}"
            );
        }

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            var authorRole = user.Role;
            var roleBadgeClass = authorRole switch {
                "PIC" => "bg-amber-50 text-amber-700 border-amber-100",
                "Tester" => "bg-violet-50 text-violet-700 border-violet-100",
                _ => "bg-slate-50 text-slate-600 border-slate-100"
            };
            return Json(new { 
                success = true, 
                comment = new {
                    authorName = user.FullName ?? user.UserName,
                    authorRole = authorRole,
                    roleBadgeClass = roleBadgeClass,
                    message = comment.Message,
                    createdAt = comment.CreatedAt.ToString("dd MMM, HH:mm"),
                    isSelf = true
                }
            });
        }

        TempData["Success"] = "Tanggapan berhasil dikirim.";
        return RedirectToAction(nameof(Detail), new { id = issueId });
    }

    // ── CREATE ─────────────────────────────────────────────────────────────
    [Authorize(Roles = "Admin,Tester,Intern")]
    public async Task<IActionResult> Create(int? taskId)
    {
        if (taskId.HasValue)
        {
            var task = await _db.TestingTasks.Include(t => t.PIC).FirstOrDefaultAsync(t => t.Id == taskId.Value);
            if (task != null)
            {
                ViewBag.Task = task;
                ViewBag.TaskId = taskId.Value;
            }
        }

        ViewBag.Tasks = await _db.TestingTasks.Where(t => t.IsActive).OrderBy(t => t.Title).ToListAsync();
        ViewBag.Users = await _db.Users.Where(u => u.IsActive && u.Role == "PIC").OrderBy(u => u.FullName).ToListAsync();
        
        var defaultAssignedTo = "";
        if (taskId.HasValue)
        {
            var task = await _db.TestingTasks.FindAsync(taskId.Value);
            defaultAssignedTo = task?.PICId;
        }

        return View(new IssueLog { TestingTaskId = taskId ?? 0, AssignedToId = defaultAssignedTo });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Tester,Intern")]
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
            if (model.TestingTaskId > 0)
            {
                var task = await _db.TestingTasks.Include(t => t.PIC).FirstOrDefaultAsync(t => t.Id == model.TestingTaskId);
                ViewBag.Task = task;
            }
            ViewBag.Tasks = await _db.TestingTasks.Where(t => t.IsActive).OrderBy(t => t.Title).ToListAsync();
            ViewBag.Users = await _db.Users.Where(u => u.IsActive && u.Role == "PIC").OrderBy(u => u.FullName).ToListAsync();
            return View(model);
        }

        // Jika AssignedToId tidak diset, default ke PIC dari task
        var testTask = await _db.TestingTasks.FindAsync(model.TestingTaskId);
        if (string.IsNullOrEmpty(model.AssignedToId) && testTask != null)
        {
            model.AssignedToId = testTask.PICId;
        }

        model.Description = model.Title;
        model.ReportedById = user.Id;
        model.CreatedAt = DateTime.Now;

        _db.IssueLogs.Add(model);
        await _db.SaveChangesAsync();

        // Upload screenshots
        await SaveScreensAsync(model.Id, screens, user.Id);

        // Update task status to InProgress if it was ReadyToTest
        if (testTask != null && testTask.ReadyStatus == "ReadyToTest")
        {
            testTask.ReadyStatus = "InProgress";
            await _db.SaveChangesAsync();
        }

        // Notify PIC that a new issue was reported
        if (testTask != null && !string.IsNullOrEmpty(testTask.PICId) && testTask.PICId != user.Id)
        {
            await _notif.CreateAsync(
                testTask.PICId,
                $"Issue baru dilaporkan: [{model.Priority}] {model.Title} ({testTask.SubModuleCode})",
                $"/IssueLog/Detail/{model.Id}"
            );
        }

        TempData["Success"] = "Issue berhasil dicatat.";
        return RedirectToAction(nameof(Index), new { taskId = model.TestingTaskId > 0 ? (int?)model.TestingTaskId : null });
    }

    // ── EDIT ───────────────────────────────────────────────────────────────
    [HttpGet]
    [Authorize(Roles = "Admin,Tester,Intern")]
    public async Task<IActionResult> Edit(int id)
    {
        var issue = await _db.IssueLogs
            .Include(i => i.TestingTask)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (issue == null) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        if (issue.ReportedById != user.Id)
            return Forbid();

        ViewBag.Tasks = await _db.TestingTasks.Where(t => t.IsActive).OrderBy(t => t.Title).ToListAsync();
        ViewBag.Users = await _db.Users.Where(u => u.IsActive && u.Role == "PIC").OrderBy(u => u.FullName).ToListAsync();
        return View(issue);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Tester,Intern")]
    public async Task<IActionResult> Edit(int id, IssueLog model, List<IFormFile>? screens)
    {
        var issue = await _db.IssueLogs.FirstOrDefaultAsync(i => i.Id == id);
        if (issue == null) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        if (issue.ReportedById != user.Id)
            return Forbid();

        // Remove validation errors for TestingTask navigation property
        ModelState.Remove("TestingTask");
        ModelState.Remove("ReportedBy");

        if (ModelState.IsValid)
        {
            issue.Title = model.Title;
            issue.MenuName = model.MenuName;
            issue.Description = model.Title;
            issue.StepsToReproduce = model.StepsToReproduce;
            issue.ExpectedResult = model.ExpectedResult;
            issue.ActualResult = model.ActualResult;
            issue.Priority = model.Priority;
            issue.IssueType = model.IssueType;
            issue.TestingTaskId = model.TestingTaskId;
            if (model.AssignedToId != null)
            {
                issue.AssignedToId = model.AssignedToId;
            }

            await _db.SaveChangesAsync();

            if (screens != null && screens.Count > 0)
            {
                await SaveScreensAsync(issue.Id, screens, user.Id);
            }

            TempData["Success"] = "Bug berhasil diperbarui.";
            return RedirectToAction(nameof(Detail), new { id = issue.Id });
        }

        ViewBag.Tasks = await _db.TestingTasks.Where(t => t.IsActive).OrderBy(t => t.Title).ToListAsync();
        ViewBag.Users = await _db.Users.Where(u => u.IsActive && u.Role == "PIC").OrderBy(u => u.FullName).ToListAsync();
        return View(model);
    }

    // ── DELETE ─────────────────────────────────────────────────────────────
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Tester,Intern")]
    public async Task<IActionResult> Delete(int id)
    {
        var issue = await _db.IssueLogs.Include(i => i.Screens).FirstOrDefaultAsync(i => i.Id == id);
        if (issue == null) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        if (issue.ReportedById != user.Id)
            return Forbid();

        // Delete associated screens
        foreach (var screen in issue.Screens)
        {
            var fullPath = Path.Combine(_env.WebRootPath, screen.FilePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
        }

        _db.IssueLogs.Remove(issue);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Bug berhasil dihapus.";
        return RedirectToAction(nameof(Index));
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

        var isReporter = issue.ReportedById == user.Id;
        var isAssignedPIC = issue.AssignedToId == user.Id;

        if (!isReporter && !isAssignedPIC)
        {
            return Forbid();
        }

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
        else
        {
            issue.Resolution = resolution;
        }

        await _db.SaveChangesAsync();

        // Notify reporter on any status update
        if (issue.ReportedById != user.Id)
        {
            string message;
            if (status == "ReadyForRetest")
            {
                string noteSuffix = !string.IsNullOrEmpty(resolution) ? $". Catatan: \"{resolution}\"" : "";
                message = $"Bug '{issue.Title}' siap untuk di-retest! Silakan verifikasi perbaikan{noteSuffix}.";
            }
            else
            {
                string statusName = status switch {
                    "Open" => "Open (Buka)",
                    "InProgress" => "InProgress (Perbaikan)",
                    "ReadyForRetest" => "ReadyForRetest (Siap Retest)",
                    "Resolved" => "Resolved (Tuntas)",
                    "Closed" => "Closed (Tutup)",
                    "Reopened" => "Reopened (Buka Kembali)",
                    _ => status
                };
                string noteSuffix = !string.IsNullOrEmpty(resolution) ? $". Catatan: \"{resolution}\"" : "";
                message = $"Status bug '{issue.Title}' diperbarui menjadi {statusName} oleh {user.FullName ?? user.UserName}{noteSuffix}";
            }

            await _notif.CreateAsync(
                issue.ReportedById,
                message,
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

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        if (issue.ReportedById != currentUser.Id)
        {
            return Forbid();
        }

        var prevAssignee = issue.AssignedToId;
        issue.AssignedToId = string.IsNullOrEmpty(assignedToId) ? null : assignedToId;
        await _db.SaveChangesAsync();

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

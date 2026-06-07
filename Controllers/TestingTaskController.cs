using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.Services;

namespace TestCaseMS.Controllers;

[Authorize(Roles = "Admin,PIC")]
public class TestingTaskController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly NotificationService _notif;
    private readonly GoogleSheetsService _sheets;

    public TestingTaskController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        NotificationService notif,
        GoogleSheetsService sheets)
    {
        _db = db;
        _userManager = userManager;
        _notif = notif;
        _sheets = sheets;
    }

    public async Task<IActionResult> Index()
    {
        var tasks = await _db.TestingTasks
            .Include(t => t.AssignedTo)
            .Include(t => t.Progress)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

        return View(tasks);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(int? projectId = null)
    {
        ViewBag.Interns   = await _userManager.GetUsersInRoleAsync("Intern");
        ViewBag.Projects  = await _db.QEProjects.OrderBy(p => p.Name).ToListAsync();
        ViewBag.AllUsers  = await _db.Users.Where(u => u.IsActive).OrderBy(u => u.FullName).ToListAsync();
        return View(new TestingTask { Deadline = DateTime.Now.AddDays(7), QEProjectId = projectId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(TestingTask model)
    {
        model.AssignedById  = _userManager.GetUserId(User)!;
        model.CreatedAt     = DateTime.Now;
        model.IsActive      = true;
        model.ReadyStatus   = "Pending";
        model.ParentModuleCode = (model.SubModuleCode ?? "").Split('.')[0];

        string assignedToId = model.AssignedToId ?? "";

        // Remove navigation properties and server-set fields from validation
        ModelState.Remove(nameof(model.AssignedById));
        ModelState.Remove(nameof(model.AssignedBy));
        ModelState.Remove(nameof(model.AssignedToId));
        ModelState.Remove(nameof(model.AssignedTo));
        ModelState.Remove(nameof(model.ParentModuleCode));
        ModelState.Remove(nameof(model.ReadyStatus));
        ModelState.Remove(nameof(model.ReadyAt));
        ModelState.Remove(nameof(model.PIC));
        ModelState.Remove(nameof(model.PICId));
        ModelState.Remove(nameof(model.QEProject));
        ModelState.Remove(nameof(model.IssueLogs));
        ModelState.Remove(nameof(model.Progress));

        if (!ModelState.IsValid)
        {
            // Re-populate all ViewBag data
            ViewBag.Interns  = await _userManager.GetUsersInRoleAsync("Intern");
            ViewBag.Projects = await _db.QEProjects.OrderBy(p => p.Name).ToListAsync();
            ViewBag.AllUsers = await _db.Users.Where(u => u.IsActive).OrderBy(u => u.FullName).ToListAsync();
            return View(model);
        }

        if (assignedToId == "ALL")
        {
            model.AssignedToId = null; // null means ALL interns
        }
        else
        {
            model.AssignedToId = string.IsNullOrEmpty(assignedToId) ? null : assignedToId;
        }

        _db.TestingTasks.Add(model);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Tugas berhasil dibuat sebagai DRAFT. Jangan lupa Publish jika sudah siap dites.";

        return RedirectToAction(nameof(Detail), new { id = model.Id });
    }

    public async Task<IActionResult> Detail(int id)
    {
        var task = await _db.TestingTasks
            .Include(t => t.AssignedTo)
            .Include(t => t.Progress)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task == null) return NotFound();

        // Auto-sync progress when viewing detail
        if (!string.IsNullOrEmpty(task.GoogleSheetsUrl))
        {
            var sheetId = _sheets.ExtractSpreadsheetId(task.GoogleSheetsUrl);
            if (!string.IsNullOrEmpty(sheetId))
            {
                try
                {
                    var (total, ok, notOk, belum) = await _sheets.ReadSheetProgressAsync(sheetId, "");
                    var percent = total > 0 ? Math.Round((double)ok / total * 100, 2) : 0;

                    if (task.Progress == null)
                    {
                        task.Progress = new TestingProgress
                        {
                            TestingTaskId = task.Id,
                            SubModuleCode = task.SubModuleCode,
                            TotalTestCase = total,
                            OkCount = ok,
                            NotOkCount = notOk,
                            BelumDitestCount = belum,
                            ProgressPercent = percent,
                            LastSyncAt = DateTime.Now
                        };
                        _db.TestingProgresses.Add(task.Progress);
                    }
                    else
                    {
                        task.Progress.TotalTestCase = total;
                        task.Progress.OkCount = ok;
                        task.Progress.NotOkCount = notOk;
                        task.Progress.BelumDitestCount = belum;
                        task.Progress.ProgressPercent = percent;
                        task.Progress.LastSyncAt = DateTime.Now;
                        task.Progress.LastErrorMessage = null;
                    }
                    await _db.SaveChangesAsync();
                }
                catch (Exception)
                {
                    // Ignore background sync errors so it still loads the page
                }
            }
        }

        return View(task);
    }

    [HttpPost]
    public async Task<IActionResult> SyncNow(int id)
    {
        var task = await _db.TestingTasks.Include(t => t.Progress).FirstOrDefaultAsync(t => t.Id == id);
        if (task == null || string.IsNullOrEmpty(task.GoogleSheetsUrl)) return NotFound();

        var sheetId = _sheets.ExtractSpreadsheetId(task.GoogleSheetsUrl);
        if (!string.IsNullOrEmpty(sheetId))
        {
            try
            {
                var (total, ok, notOk, belum) = await _sheets.ReadSheetProgressAsync(sheetId, "");
                var percent = total > 0 ? Math.Round((double)ok / total * 100, 2) : 0;

                if (task.Progress == null)
                {
                    task.Progress = new TestingProgress
                    {
                        TestingTaskId = task.Id,
                        SubModuleCode = task.SubModuleCode,
                        TotalTestCase = total,
                        OkCount = ok,
                        NotOkCount = notOk,
                        BelumDitestCount = belum,
                        ProgressPercent = percent,
                        LastSyncAt = DateTime.Now
                    };
                    _db.TestingProgresses.Add(task.Progress);
                }
                else
                {
                    task.Progress.TotalTestCase = total;
                    task.Progress.OkCount = ok;
                    task.Progress.NotOkCount = notOk;
                    task.Progress.BelumDitestCount = belum;
                    task.Progress.ProgressPercent = percent;
                    task.Progress.LastSyncAt = DateTime.Now;
                    task.Progress.LastErrorMessage = null;
                }
                await _db.SaveChangesAsync();
                TempData["Success"] = "Sync berhasil.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal sync: " + ex.Message;
            }
        }
        return RedirectToAction(nameof(Detail), new { id = task.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Publish(int id)
    {
        var task = await _db.TestingTasks.Include(t => t.AssignedTo).FirstOrDefaultAsync(t => t.Id == id);
        if (task == null) return NotFound();

        task.ReadyStatus = "ReadyToTest";
        task.ReadyAt = DateTime.Now;
        await _db.SaveChangesAsync();

        if (task.AssignedToId != null)
        {
            await _notif.CreateAsync(
                task.AssignedToId,
                $"Tugas Siap Dites: {task.Title} ({task.SubModuleCode})",
                $"/TestingTask/Detail/{task.Id}"
            );
        }
        else 
        {
            var interns = await _userManager.GetUsersInRoleAsync("Intern");
            foreach(var intern in interns.Where(i => i.IsActive))
            {
                await _notif.CreateAsync(
                    intern.Id,
                    $"Tugas Siap Dites: {task.Title} ({task.SubModuleCode})",
                    $"/TestingTask/Detail/{task.Id}"
                );
            }
        }

        TempData["Success"] = "Modul berhasil di-publish dan notifikasi telah dikirim ke pemagang.";
        return RedirectToAction(nameof(Detail), new { id = task.Id });
    }
}

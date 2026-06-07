using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.Services;

namespace TestCaseMS.Controllers;

[Authorize(Roles = "Tester,Intern")]
public class MyTaskController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly GoogleSheetsService _sheets;

    public MyTaskController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        GoogleSheetsService sheets)
    {
        _db = db;
        _userManager = userManager;
        _sheets = sheets;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        var tasks = await _db.TestingTasks
            .Include(t => t.Progress)
            .Where(t => t.AssignedToId == userId || t.AssignedToId == null)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

        var reportedIssues = await _db.IssueLogs
            .Include(i => i.TestingTask)
            .Include(i => i.AssignedTo)
            .Where(i => i.ReportedById == userId)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync();

        ViewBag.ReportedIssues = reportedIssues;
        return View(tasks);
    }

    public async Task<IActionResult> Detail(int id)
    {
        var userId = _userManager.GetUserId(User);
        var task = await _db.TestingTasks
            .Include(t => t.Progress)
            .Include(t => t.PIC)
            .FirstOrDefaultAsync(t => t.Id == id && (t.AssignedToId == userId || t.AssignedToId == null));
        if (task == null) return NotFound();
        return View(task);
    }

    // ── AJAX: real-time progress dari Google Sheets ─────────────────────
    [HttpGet]
    public async Task<IActionResult> GetProgress(int id)
    {
        var userId = _userManager.GetUserId(User);
        var task = await _db.TestingTasks
            .Include(t => t.Progress)
            .FirstOrDefaultAsync(t => t.Id == id && (t.AssignedToId == userId || t.AssignedToId == null));

        if (task == null) return NotFound();

        // Baca langsung dari Google Sheets saat ini
        var sheetId = _sheets.ExtractSpreadsheetId(task.GoogleSheetsUrl);
        if (string.IsNullOrEmpty(sheetId))
            return Json(new { ok = false, message = "URL Sheets tidak valid." });

        try
        {
            var (total, ok, notOk, belum) = await _sheets.ReadSheetProgressAsync(sheetId, "");
            var pct = total > 0 ? Math.Round((double)ok / total * 100, 1) : 0.0;

            // Simpan ke DB juga
            if (task.Progress == null)
            {
                task.Progress = new TestingProgress
                {
                    TestingTaskId    = task.Id,
                    SubModuleCode    = task.SubModuleCode,
                    TotalTestCase    = total,
                    OkCount          = ok,
                    NotOkCount       = notOk,
                    BelumDitestCount = belum,
                    ProgressPercent  = pct,
                    LastSyncAt       = DateTime.Now
                };
                _db.TestingProgresses.Add(task.Progress);
            }
            else
            {
                task.Progress.TotalTestCase    = total;
                task.Progress.OkCount          = ok;
                task.Progress.NotOkCount       = notOk;
                task.Progress.BelumDitestCount = belum;
                task.Progress.ProgressPercent  = pct;
                task.Progress.LastSyncAt       = DateTime.Now;
                task.Progress.LastErrorMessage = null;
            }
            await _db.SaveChangesAsync();

            return Json(new
            {
                ok         = true,
                total,
                okCount    = ok,
                notOk,
                belum,
                pct,
                lastSync   = DateTime.Now.ToString("HH:mm:ss")
            });
        }
        catch (Exception ex)
        {
            return Json(new { ok = false, message = ex.Message });
        }
    }
}

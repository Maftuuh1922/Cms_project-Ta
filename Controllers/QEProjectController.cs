using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;

namespace TestCaseMS.Controllers;

[Authorize]
public class QEProjectController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public QEProjectController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // ── LIST ALL PROJECTS ────────────────────────────────────────────────────
    public async Task<IActionResult> Index()
    {
        var projects = await _db.QEProjects
            .Include(p => p.CreatedBy)
            .Include(p => p.TestingTasks)
                .ThenInclude(t => t.Progress)
            .Include(p => p.TestingTasks)
                .ThenInclude(t => t.AssignedTo)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        return View(projects);
    }

    // ── PROJECT DETAIL ───────────────────────────────────────────────────────
    public async Task<IActionResult> Detail(int id)
    {
        var project = await _db.QEProjects
            .Include(p => p.CreatedBy)
            .Include(p => p.TestingTasks)
                .ThenInclude(t => t.Progress)
            .Include(p => p.TestingTasks)
                .ThenInclude(t => t.AssignedTo)
            .Include(p => p.TestingTasks)
                .ThenInclude(t => t.PIC)
            .Include(p => p.TestingTasks)
                .ThenInclude(t => t.IssueLogs)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project == null) return NotFound();

        // Tasks that are NOT yet assigned to any project (available to link)
        var availableTasks = await _db.TestingTasks
            .Include(t => t.AssignedTo)
            .Include(t => t.Progress)
            .Where(t => t.QEProjectId == null && t.IsActive)
            .OrderBy(t => t.SubModuleCode)
            .ToListAsync();

        ViewBag.AvailableTasks = availableTasks;
        return View(project);
    }

    // ── LINK TASKS TO PROJECT ─────────────────────────────────────────────────
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkTasks(int id, List<int> taskIds)
    {
        if (taskIds == null || taskIds.Count == 0)
        {
            TempData["Error"] = "Pilih minimal satu tugas untuk ditambahkan.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        var tasks = await _db.TestingTasks
            .Where(t => taskIds.Contains(t.Id))
            .ToListAsync();

        foreach (var t in tasks)
            t.QEProjectId = id;

        await _db.SaveChangesAsync();
        TempData["Success"] = $"{tasks.Count} modul berhasil ditambahkan ke proyek.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── UNLINK TASK FROM PROJECT ──────────────────────────────────────────────
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnlinkTask(int id, int taskId)
    {
        var task = await _db.TestingTasks.FindAsync(taskId);
        if (task != null)
        {
            task.QEProjectId = null;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Modul '{task.SubModuleCode}' berhasil dilepas dari proyek.";
        }
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── CREATE ───────────────────────────────────────────────────────────────
    [Authorize(Roles = "Admin")]
    public IActionResult Create()
    {
        return View(new QEProject { StartDate = DateTime.Now, Deadline = DateTime.Now.AddMonths(3) });
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(QEProject model)
    {
        ModelState.Remove(nameof(model.CreatedBy));
        ModelState.Remove(nameof(model.CreatedById));
        ModelState.Remove(nameof(model.TestingTasks));

        if (!ModelState.IsValid)
            return View(model);

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        model.CreatedById = user.Id;
        model.CreatedAt = DateTime.Now;

        _db.QEProjects.Add(model);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Proyek \"{model.Name}\" berhasil dibuat.";
        return RedirectToAction(nameof(Detail), new { id = model.Id });
    }

    // ── EDIT ─────────────────────────────────────────────────────────────────
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int id)
    {
        var project = await _db.QEProjects.FindAsync(id);
        if (project == null) return NotFound();
        return View(project);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, QEProject model)
    {
        if (id != model.Id) return BadRequest();

        ModelState.Remove(nameof(model.CreatedBy));
        ModelState.Remove(nameof(model.CreatedById));
        ModelState.Remove(nameof(model.TestingTasks));

        if (!ModelState.IsValid)
            return View(model);

        var existing = await _db.QEProjects.FindAsync(id);
        if (existing == null) return NotFound();

        existing.Name        = model.Name;
        existing.Description = model.Description;
        existing.Client      = model.Client;
        existing.Status      = model.Status;
        existing.StartDate   = model.StartDate;
        existing.Deadline    = model.Deadline;
        existing.DriveFolderUrl = model.DriveFolderUrl;

        await _db.SaveChangesAsync();
        TempData["Success"] = "Proyek berhasil diperbarui.";
        return RedirectToAction(nameof(Detail), new { id = existing.Id });
    }

    // ── DELETE ───────────────────────────────────────────────────────────────
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var project = await _db.QEProjects.FindAsync(id);
        if (project == null) return NotFound();

        // Unlink tasks before deleting
        var tasks = await _db.TestingTasks.Where(t => t.QEProjectId == id).ToListAsync();
        foreach (var t in tasks) t.QEProjectId = null;

        _db.QEProjects.Remove(project);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Proyek \"{project.Name}\" berhasil dihapus.";
        return RedirectToAction(nameof(Index));
    }

    // ── ASSIGN TASK TO PROJECT (AJAX) ────────────────────────────────────────
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AssignTask(int projectId, int taskId)
    {
        var task = await _db.TestingTasks.FindAsync(taskId);
        if (task == null) return NotFound();

        task.QEProjectId = projectId;
        await _db.SaveChangesAsync();
        return Ok(new { ok = true });
    }
}

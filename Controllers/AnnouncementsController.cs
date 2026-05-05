using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;

namespace TestCaseMS.Controllers;

[Authorize]
public class AnnouncementsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public AnnouncementsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User)!;
        var announcements = await _db.Announcements
            .Include(a => a.CreatedBy)
            .Include(a => a.Reads)
            .Where(a => !a.IsArchived)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        ViewBag.ReadIds = await _db.AnnouncementReads
            .Where(r => r.UserId == userId)
            .Select(r => r.AnnouncementId)
            .ToListAsync();

        return View(announcements);
    }

    public async Task<IActionResult> Details(int id)
    {
        var ann = await _db.Announcements
            .Include(a => a.CreatedBy)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (ann == null) return NotFound();

        var userId = _userManager.GetUserId(User)!;
        if (!_db.AnnouncementReads.Any(r => r.AnnouncementId == id && r.UserId == userId))
        {
            _db.AnnouncementReads.Add(new AnnouncementRead
            {
                AnnouncementId = id,
                UserId = userId,
                ReadAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
        }

        return View(ann);
    }

    [Authorize(Roles = "Admin,Intern")]
    public IActionResult Create() => View();

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(Announcement model)
    {
        ModelState.Remove(nameof(model.CreatedById));
        if (!ModelState.IsValid) return View(model);

        model.CreatedById = _userManager.GetUserId(User)!;
        model.CreatedAt = DateTime.UtcNow;
        _db.Announcements.Add(model);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int id)
    {
        var ann = await _db.Announcements.FindAsync(id);
        if (ann == null) return NotFound();
        return View(ann);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int id, Announcement model)
    {
        if (id != model.Id) return BadRequest();
        ModelState.Remove(nameof(model.CreatedById));
        if (!ModelState.IsValid) return View(model);

        var existing = await _db.Announcements.FindAsync(id);
        if (existing == null) return NotFound();

        existing.Title = model.Title;
        existing.Content = model.Content;
        existing.Category = model.Category;
        existing.IsArchived = model.IsArchived;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Archive(int id)
    {
        var ann = await _db.Announcements.FindAsync(id);
        if (ann != null) { ann.IsArchived = true; await _db.SaveChangesAsync(); }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var ann = await _db.Announcements.FindAsync(id);
        if (ann != null) { _db.Announcements.Remove(ann); await _db.SaveChangesAsync(); }
        return RedirectToAction(nameof(Index));
    }
}

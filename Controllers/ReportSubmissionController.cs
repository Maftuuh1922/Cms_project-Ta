using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.Services;

namespace TestCaseMS.Controllers;

[Authorize]
public class ReportSubmissionController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly NotificationService _notificationService;

    public ReportSubmissionController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, NotificationService notificationService)
    {
        _context = context;
        _userManager = userManager;
        _notificationService = notificationService;
    }

    [Authorize(Roles = "Intern")]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        var reports = await _context.InternReports
            .Where(r => r.InternId == user.Id)
            .OrderByDescending(r => r.SubmittedAt)
            .ToListAsync();

        return View(reports);
    }

    [Authorize(Roles = "Intern")]
    public IActionResult Create()
    {
        return View();
    }

    [HttpPost]
    [Authorize(Roles = "Intern")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(InternReport model)
    {
        if (ModelState.IsValid)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            model.InternId = user.Id;
            model.SubmittedAt = DateTime.Now;
            model.IsRead = false;

            _context.InternReports.Add(model);
            await _context.SaveChangesAsync();

            // Notify all admins (Pembimbing)
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            foreach (var admin in admins)
            {
                await _notificationService.CreateAsync(
                    admin.Id,
                    $"Laporan baru dari {user.FullName ?? user.UserName}: {model.Title}",
                    $"/ReportSubmission/AllReports?highlight={model.Id}"
                );
            }

            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AllReports(ReportType? type, string? internId, DateTime? date, string? sort)
    {
        var query = _context.InternReports
            .Include(r => r.Intern)
            .AsQueryable();

        if (type.HasValue)
        {
            query = query.Where(r => r.Type == type.Value);
        }

        if (!string.IsNullOrEmpty(internId))
        {
            query = query.Where(r => r.InternId == internId);
        }

        if (date.HasValue)
        {
            query = query.Where(r => r.SubmittedAt.Date == date.Value.Date);
        }

        if (sort == "nama_asc")
            query = query.OrderBy(r => r.Intern!.FullName);
        else if (sort == "nama_desc")
            query = query.OrderByDescending(r => r.Intern!.FullName);
        else if (sort == "tanggal_lama")
            query = query.OrderBy(r => r.SubmittedAt);
        else
            query = query.OrderByDescending(r => r.SubmittedAt);

        var reports = await query.ToListAsync();

        var interns = await _userManager.GetUsersInRoleAsync("Intern");
        ViewBag.Interns = interns;
        ViewBag.Sort = sort;

        return View(reports);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> MarkAsRead(int id)
    {
        var report = await _context.InternReports.FindAsync(id);
        if (report != null && !report.IsRead)
        {
            report.IsRead = true;
            report.ReadAt = DateTime.Now;
            await _context.SaveChangesAsync();
        }

        return Ok();
    }
}

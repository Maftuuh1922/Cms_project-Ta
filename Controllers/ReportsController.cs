using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.Services;

namespace TestCaseMS.Controllers;

[Authorize]
public class ReportsController : Controller
{
    private readonly ReportService _reportService;
    private readonly SsrsReportService _ssrs;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _context;

    public ReportsController(
        ReportService reportService,
        SsrsReportService ssrs,
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext context)
    {
        _reportService = reportService;
        _ssrs = ssrs;
        _userManager = userManager;
        _context = context;
    }

    // ─── Index + filter state ─────────────────────────────────────

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Index(DateTime? startDate, DateTime? endDate, string? internId)
    {
        var isAdmin = User.IsInRole("Admin");

        // Default periode: 7 hari terakhir jika tidak dipilih
        if (!startDate.HasValue || !endDate.HasValue)
        {
            endDate = DateTime.Today;
            startDate = endDate.Value.AddDays(-7);
        }

        ViewBag.StartDate = startDate.Value.Date;
        ViewBag.EndDate = endDate.Value.Date;
        ViewBag.InternId = internId ?? string.Empty;

        if (isAdmin)
        {
            var interns = await _context.Users
                .Where(u => u.Role == "Intern" && u.IsActive)
                .OrderBy(u => u.FullName)
                .ToListAsync();

            ViewBag.Interns = interns;
        }

        return View();
    }

    // ─── Intern: personal progress (Excel lokal) ──────────────────

    public async Task<IActionResult> MyProgressExcel()
    {
        var userId = _userManager.GetUserId(User)!;
        var bytes = await _reportService.GenerateMyProgressExcelAsync(userId);
        var name = User.Identity?.Name?.Replace("@", "_").Replace(".", "_") ?? "intern";
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Progress_{name}_{DateTime.Now:yyyyMMdd}.xlsx");
    }

    // ─── Admin-only reports (Excel/PDF lokal) ─────────────────────

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> TasksExcel()
    {
        var bytes = await _reportService.GenerateTaskExcelAsync();
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Laporan_Tasks_{DateTime.Now:yyyyMMdd}.xlsx");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> TasksPdf()
    {
        var bytes = await _reportService.GenerateTaskPdfAsync();
        return File(bytes, "application/pdf", $"Laporan_Tasks_{DateTime.Now:yyyyMMdd}.pdf");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> InternProgressExcel()
    {
        var bytes = await _reportService.GenerateInternProgressExcelAsync();
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Progress_Intern_{DateTime.Now:yyyyMMdd}.xlsx");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DocumentsExcel()
    {
        var bytes = await _reportService.GenerateDocumentExcelAsync();
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Laporan_Dokumen_{DateTime.Now:yyyyMMdd}.xlsx");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AnnouncementsExcel()
    {
        var bytes = await _reportService.GenerateAnnouncementExcelAsync();
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Laporan_Pengumuman_{DateTime.Now:yyyyMMdd}.xlsx");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AnnouncementsPdf()
    {
        var bytes = await _reportService.GenerateAnnouncementPdfAsync();
        return File(bytes, "application/pdf", $"Laporan_Pengumuman_{DateTime.Now:yyyyMMdd}.pdf");
    }

    // ─── Admin-only reports (CSV) ────────────────────────────────

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> TasksCsv()
    {
        var bytes = await _reportService.GenerateTaskCsvAsync();
        return File(bytes, "text/csv", $"Laporan_Tasks_{DateTime.Now:yyyyMMdd}.csv");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> InternProgressCsv()
    {
        var bytes = await _reportService.GenerateInternProgressCsvAsync();
        return File(bytes, "text/csv", $"Progress_Intern_{DateTime.Now:yyyyMMdd}.csv");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DocumentsCsv()
    {
        var bytes = await _reportService.GenerateDocumentCsvAsync();
        return File(bytes, "text/csv", $"Laporan_Dokumen_{DateTime.Now:yyyyMMdd}.csv");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AnnouncementsCsv()
    {
        var bytes = await _reportService.GenerateAnnouncementCsvAsync();
        return File(bytes, "text/csv", $"Laporan_Pengumuman_{DateTime.Now:yyyyMMdd}.csv");
    }

    // ─── SSRS Image endpoints (PNG — displayed in browser) ──────

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SsrsTaskSummaryImage(DateTime? startDate, DateTime? endDate, string? internId)
    {
        var bytes = await _ssrs.RenderTaskSummaryAsync("PNG", startDate, endDate, internId);
        return File(bytes, "image/png");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SsrsInternProgressImage(DateTime? startDate, DateTime? endDate, string? internId)
    {
        var bytes = await _ssrs.RenderInternProgressAsync("PNG", startDate, endDate, internId);
        return File(bytes, "image/png");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SsrsWeeklyTrendImage(DateTime? startDate, DateTime? endDate, string? internId)
    {
        var bytes = await _ssrs.RenderWeeklyTrendAsync("PNG", startDate, endDate, internId);
        return File(bytes, "image/png");
    }

    // ─── SSRS PDF downloads (RDL rendering) ──────────────────────

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SsrsTaskSummaryPdf(DateTime? startDate, DateTime? endDate, string? internId)
    {
        var bytes = await _ssrs.RenderTaskSummaryAsync("PDF", startDate, endDate, internId);
        return File(bytes, "application/pdf", $"TaskSummary_{DateTime.Now:yyyyMMdd}.pdf");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SsrsInternProgressPdf(DateTime? startDate, DateTime? endDate, string? internId)
    {
        var bytes = await _ssrs.RenderInternProgressAsync("PDF", startDate, endDate, internId);
        return File(bytes, "application/pdf", $"InternProgress_{DateTime.Now:yyyyMMdd}.pdf");
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SsrsWeeklyTrendPdf(DateTime? startDate, DateTime? endDate, string? internId)
    {
        var bytes = await _ssrs.RenderWeeklyTrendAsync("PDF", startDate, endDate, internId);
        return File(bytes, "application/pdf", $"WeeklyTrend_{DateTime.Now:yyyyMMdd}.pdf");
    }

    // ─── JSON API endpoints for Chart.js ──────────────────────────

    public async Task<IActionResult> ChartTaskSummaryData(DateTime? startDate, DateTime? endDate, string? internId)
    {
        var query = _context.Tasks.AsQueryable();
        if (!User.IsInRole("Admin"))
        {
            var userId = _userManager.GetUserId(User);
            query = query.Where(t => t.AssignedToId == userId);
        }
        if (startDate.HasValue) query = query.Where(t => t.CreatedAt >= startDate.Value.Date);
        if (endDate.HasValue) query = query.Where(t => t.CreatedAt <= endDate.Value.Date.AddDays(1));
        if (!string.IsNullOrEmpty(internId)) query = query.Where(t => t.AssignedToId == internId);

        var tasks = await query.ToListAsync();
        var groups = tasks.GroupBy(t => t.Status).Select(g => new {
            label = StatusLabel(g.Key),
            count = g.Count()
        }).ToList();

        int total = groups.Sum(x => x.count);
        return Json(new {
            labels = groups.Select(g => g.label),
            counts = groups.Select(g => g.count),
            percentages = groups.Select(g => total > 0 ? Math.Round(g.count * 100.0 / total, 1) : 0),
            total
        });
    }

    public async Task<IActionResult> ChartInternProgressData(DateTime? startDate, DateTime? endDate, string? internId)
    {
        var taskQuery = _context.Tasks.Include(t => t.AssignedTo).AsQueryable();
        if (!User.IsInRole("Admin"))
        {
            var userId = _userManager.GetUserId(User);
            taskQuery = taskQuery.Where(t => t.AssignedToId == userId);
        }
        if (startDate.HasValue) taskQuery = taskQuery.Where(t => t.CreatedAt >= startDate.Value.Date);
        if (endDate.HasValue) taskQuery = taskQuery.Where(t => t.CreatedAt <= endDate.Value.Date.AddDays(1));
        if (!string.IsNullOrEmpty(internId)) taskQuery = taskQuery.Where(t => t.AssignedToId == internId);

        var tasks = await taskQuery.ToListAsync();
        var internNames = tasks.Where(t => t.AssignedTo != null)
            .Select(t => t.AssignedTo!.FullName).Distinct().OrderBy(n => n).ToList();

        var statuses = new[] {
            Models.TaskStatus.Todo, Models.TaskStatus.OnProgress,
            Models.TaskStatus.NeedsReview, Models.TaskStatus.Revision,
            Models.TaskStatus.Done
        };

        var datasets = statuses.Select(s => new {
            label = StatusLabel(s),
            data = internNames.Select(name =>
                tasks.Count(t => t.AssignedTo != null && t.AssignedTo.FullName == name && t.Status == s)
            )
        });

        return Json(new { labels = internNames, datasets });
    }

    public async Task<IActionResult> ChartWeeklyTrendData(DateTime? startDate, DateTime? endDate, string? internId)
    {
        var query = _context.Tasks.AsQueryable();
        if (!User.IsInRole("Admin"))
        {
            var userId = _userManager.GetUserId(User);
            query = query.Where(t => t.AssignedToId == userId);
        }
        if (startDate.HasValue) query = query.Where(t => t.CreatedAt >= startDate.Value.Date);
        if (endDate.HasValue) query = query.Where(t => t.CreatedAt <= endDate.Value.Date.AddDays(1));
        if (!string.IsNullOrEmpty(internId)) query = query.Where(t => t.AssignedToId == internId);

        var tasks = await query.ToListAsync();
        var culture = CultureInfo.GetCultureInfo("id-ID");
        var calendar = culture.Calendar;

        var weekGroups = tasks
            .GroupBy(t => {
                var w = calendar.GetWeekOfYear(t.CreatedAt, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
                return new { t.CreatedAt.Year, Week = w };
            })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Week)
            .Select(g => new {
                label = $"W{g.Key.Week} ({g.Key.Year})",
                created = g.Count(),
                completed = g.Count(t => t.Status == Models.TaskStatus.Done)
            }).ToList();

        return Json(new {
            labels = weekGroups.Select(w => w.label),
            created = weekGroups.Select(w => w.created),
            completed = weekGroups.Select(w => w.completed)
        });
    }

    private static string StatusLabel(Models.TaskStatus status) => status switch
    {
        Models.TaskStatus.Todo => "Todo",
        Models.TaskStatus.OnProgress => "Dikerjakan",
        Models.TaskStatus.NeedsReview => "Review",
        Models.TaskStatus.Revision => "Revisi",
        Models.TaskStatus.Done => "Selesai",
        _ => status.ToString()
    };
}


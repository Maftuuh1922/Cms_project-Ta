using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;

namespace TestCaseMS.Controllers;

// Shared DTO used by WebhookController and SyncSheetsProgressJob as well
public record ProgressSummaryDto(
    int TotalTestCase,
    int TotalOk,
    int TotalNotOk,
    int TotalBelum,
    double OverallProgress,
    int TotalBugs);

[ApiController]
[Route("api/testing-progress")]
[Authorize]
public class TestingProgressApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;

    public TestingProgressApiController(ApplicationDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromQuery] string? secret)
    {
        // Izinkan jika user terautentikasi via session cookie OR mengirim secret key yang valid
        var expectedSecret = _config["Webhook:Secret"];
        bool isAuthenticated = User.Identity?.IsAuthenticated == true;
        bool isAuthorized = isAuthenticated || (!string.IsNullOrEmpty(secret) && secret == expectedSecret);
        
        if (!isAuthorized)
        {
            // Cek header X-Webhook-Secret jika query param kosong
            var headerSecret = Request.Headers["X-Webhook-Secret"].ToString();
            if (string.IsNullOrEmpty(headerSecret) || headerSecret != expectedSecret)
            {
                return Unauthorized(new { error = "Unauthorized. Please login or provide a valid secret key." });
            }
        }

        var summary = await BuildSummaryAsync(_db);
        
        // Dapatkan juga detail per modul
        var modules = await _db.TestingProgresses
            .Include(p => p.TestingTask)
            .Where(p => p.TestingTask != null && p.TestingTask.IsActive)
            .Select(p => new
            {
                taskId = p.TestingTaskId,
                code = p.SubModuleCode,
                title = p.TestingTask!.Title,
                total = p.TotalTestCase,
                ok = p.OkCount,
                notOk = p.NotOkCount,
                pending = p.BelumDitestCount,
                percent = p.ProgressPercent,
                lastSync = p.LastSyncAt,
                sheetUrl = p.TestingTask.GoogleSheetsUrl
            })
            .ToListAsync();

        object? userData = null;
        List<object> notificationsData = new();

        List<object> recentBugsData = new();

        if (isAuthenticated)
        {
            var email = User.Identity?.Name;
            if (!string.IsNullOrEmpty(email))
            {
                var appUser = await _db.Users.FirstOrDefaultAsync(u => u.UserName == email || u.Email == email);
                if (appUser != null)
                {
                    // Get the user's role
                    var roleClaim = User.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Role)?.Value;
                    string? userRole = roleClaim;
                    if (string.IsNullOrEmpty(userRole))
                    {
                        userRole = await (from ur in _db.UserRoles
                                          join r in _db.Roles on ur.RoleId equals r.Id
                                          where ur.UserId == appUser.Id
                                          select r.Name).FirstOrDefaultAsync();
                    }

                    userData = new
                    {
                        email = appUser.Email,
                        fullName = appUser.FullName ?? appUser.UserName,
                        role = userRole ?? "Guest"
                    };

                    // Get unread notifications
                    var notifs = await _db.Notifications
                        .Where(n => n.UserId == appUser.Id)
                        .OrderByDescending(n => n.CreatedAt)
                        .Take(5)
                        .Select(n => new {
                            id = n.Id,
                            message = n.Message,
                            link = n.Link,
                            isRead = n.IsRead,
                            createdAt = n.CreatedAt
                        })
                        .ToListAsync();

                    notificationsData.AddRange(notifs);

                    // Fetch recent bugs based on user role
                    bool isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase) || 
                                   string.Equals(userRole, "Administrator", StringComparison.OrdinalIgnoreCase);
                    bool isPic = string.Equals(userRole, "PIC", StringComparison.OrdinalIgnoreCase);

                    if (isAdmin)
                    {
                        var adminBugs = await _db.IssueLogs
                            .Include(i => i.ReportedBy)
                            .OrderByDescending(i => i.CreatedAt)
                            .Take(5)
                            .Select(i => new {
                                id = i.Id,
                                title = i.Title,
                                menuName = i.MenuName,
                                status = i.Status,
                                createdAt = i.CreatedAt,
                                reporterName = i.ReportedBy.FullName ?? i.ReportedBy.UserName
                            })
                            .ToListAsync();

                        foreach (var bug in adminBugs)
                        {
                            recentBugsData.Add(bug);
                        }
                    }
                    else if (isPic)
                    {
                        var picBugs = await _db.IssueLogs
                            .Include(i => i.ReportedBy)
                            .Where(i => i.AssignedToId == appUser.Id)
                            .OrderByDescending(i => i.CreatedAt)
                            .Take(5)
                            .Select(i => new {
                                id = i.Id,
                                title = i.Title,
                                menuName = i.MenuName,
                                status = i.Status,
                                createdAt = i.CreatedAt,
                                reporterName = i.ReportedBy.FullName ?? i.ReportedBy.UserName
                            })
                            .ToListAsync();

                        foreach (var bug in picBugs)
                        {
                            recentBugsData.Add(bug);
                        }
                    }
                    else
                    {
                        var userBugs = await _db.IssueLogs
                            .Where(i => i.ReportedById == appUser.Id)
                            .OrderByDescending(i => i.CreatedAt)
                            .Take(5)
                            .Select(i => new {
                                id = i.Id,
                                title = i.Title,
                                menuName = i.MenuName,
                                status = i.Status,
                                createdAt = i.CreatedAt,
                                reporterName = "Saya"
                            })
                            .ToListAsync();

                        foreach (var bug in userBugs)
                        {
                            recentBugsData.Add(bug);
                        }
                    }
                }
            }
        }

        return Ok(new
        {
            summary,
            modules,
            user = userData,
            notifications = notificationsData,
            recentBugs = recentBugsData
        });
    }

    /// <summary>
    /// Aggregates all TestingProgress rows into a summary DTO.
    /// Exposed as internal static so WebhookController can also call it.
    /// </summary>
    internal static async Task<ProgressSummaryDto> BuildSummaryAsync(ApplicationDbContext db)
    {
        var progresses = await db.TestingProgresses.ToListAsync();
        var total = progresses.Sum(p => p.TotalTestCase);
        var ok = progresses.Sum(p => p.OkCount);
        var notOk = progresses.Sum(p => p.NotOkCount);
        var belum = progresses.Sum(p => p.BelumDitestCount);
        var overallProgress = total > 0 ? Math.Round((double)ok / total * 100, 2) : 0;
        var totalBugs = await db.IssueLogs.CountAsync();
        return new ProgressSummaryDto(total, ok, notOk, belum, overallProgress, totalBugs);
    }
}

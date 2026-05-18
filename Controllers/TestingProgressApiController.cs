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
    double OverallProgress);

[ApiController]
[Route("api/testing-progress")]
[Authorize]
public class TestingProgressApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public TestingProgressApiController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var summary = await BuildSummaryAsync(_db);
        return Ok(summary);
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
        return new ProgressSummaryDto(total, ok, notOk, belum, overallProgress);
    }
}

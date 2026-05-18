using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Hubs;
using TestCaseMS.Models;
using TestCaseMS.Services;

namespace TestCaseMS.Controllers;

/// <summary>
/// Called by Google Apps Script when a spreadsheet cell is edited.
/// Validates the shared secret, syncs progress for the matching task,
/// saves to DB, then broadcasts an updated summary over SignalR.
/// </summary>
[ApiController]
[Route("api/webhook")]
public class WebhookController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly GoogleSheetsService _sheetsService;
    private readonly IHubContext<TestingProgressHub> _hub;
    private readonly IConfiguration _config;

    public WebhookController(
        ApplicationDbContext db,
        GoogleSheetsService sheetsService,
        IHubContext<TestingProgressHub> hub,
        IConfiguration config)
    {
        _db = db;
        _sheetsService = sheetsService;
        _hub = hub;
        _config = config;
    }

    // POST /api/webhook/sheets-update
    // Body: { "spreadsheetId": "...", "secret": "..." }
    [HttpPost("sheets-update")]
    public async Task<IActionResult> SheetsUpdate([FromBody] SheetsUpdateRequest request)
    {
        // 1. Validate secret
        var expectedSecret = _config["Webhook:Secret"];
        if (string.IsNullOrEmpty(request.Secret) || request.Secret != expectedSecret)
            return Unauthorized(new { ok = false, error = "Invalid secret" });

        // 2. Find the task whose GoogleSheetsUrl contains the spreadsheetId
        var task = await _db.TestingTasks
            .Include(t => t.Progress)
            .Where(t => t.IsActive && t.GoogleSheetsUrl.Contains(request.SpreadsheetId))
            .FirstOrDefaultAsync();

        if (task == null)
            return NotFound(new { ok = false, error = "No active task found for this spreadsheet" });

        // 3. Sync progress from Google Sheets
        try
        {
            var (total, ok, notOk, belum) = await _sheetsService.ReadSheetProgressAsync(request.SpreadsheetId, "");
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

            // 4. Re-aggregate overall totals and broadcast to all SignalR clients
            var summary = await BuildSummaryAsync();
            await _hub.Clients.All.SendAsync("ProgressUpdated", summary);

            return Ok(new { ok = true });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, error = ex.Message });
        }
    }

    // Aggregates all TestingProgress rows into a ProgressSummaryDto
    private async Task<ProgressSummaryDto> BuildSummaryAsync()
    {
        return await TestingProgressApiController.BuildSummaryAsync(_db);
    }
}

/// <summary>Request body shape for the sheets-update webhook.</summary>
public record SheetsUpdateRequest(string SpreadsheetId, string Secret);

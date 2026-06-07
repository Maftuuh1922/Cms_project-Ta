using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TestCaseMS.Controllers;
using TestCaseMS.Data;
using TestCaseMS.Hubs;
using TestCaseMS.Models;

namespace TestCaseMS.Jobs;

public class SyncSheetsProgressJob
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<SyncSheetsProgressJob> _logger;
    private readonly IHubContext<TestingProgressHub> _hub;

    public SyncSheetsProgressJob(
        ApplicationDbContext db,
        ILogger<SyncSheetsProgressJob> logger,
        IHubContext<TestingProgressHub> hub)
    {
        _db = db;
        _logger = logger;
        _hub = hub;
    }

    public async Task ExecuteAsync()
    {
        _logger.LogInformation("Starting SyncSheetsProgressJob");

        // Progress sudah dikelola lokal via TestCaseExecution — tidak perlu sync Google Sheets.
        // Hanya update LastSyncAt dan broadcast ke SignalR clients.

        var allProgresses = await _db.TestingProgresses.ToListAsync();

        // Update timestamp sync
        foreach (var p in allProgresses)
            p.LastSyncAt = DateTime.Now;

        await _db.SaveChangesAsync();

        // Broadcast summary ke semua SignalR clients
        var allTotal = allProgresses.Sum(p => p.TotalTestCase);
        var allOk = allProgresses.Sum(p => p.OkCount);
        var allNotOk = allProgresses.Sum(p => p.NotOkCount);
        var allBelum = allProgresses.Sum(p => p.BelumDitestCount);
        var overallProgress = allTotal > 0 ? Math.Round((double)allOk / allTotal * 100, 2) : 0;
        var totalBugs = await _db.IssueLogs.CountAsync();
        var summaryDto = new ProgressSummaryDto(allTotal, allOk, allNotOk, allBelum, overallProgress, totalBugs);
        await _hub.Clients.All.SendAsync("ProgressUpdated", summaryDto);

        _logger.LogInformation("Completed SyncSheetsProgressJob");
    }
}

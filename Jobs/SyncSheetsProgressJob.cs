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
using TestCaseMS.Services;

namespace TestCaseMS.Jobs;

public class SyncSheetsProgressJob
{
    private readonly ApplicationDbContext _db;
    private readonly GoogleSheetsService _sheetsService;
    private readonly ILogger<SyncSheetsProgressJob> _logger;
    private readonly IHubContext<TestingProgressHub> _hub;

    public SyncSheetsProgressJob(
        ApplicationDbContext db,
        GoogleSheetsService sheetsService,
        ILogger<SyncSheetsProgressJob> logger,
        IHubContext<TestingProgressHub> hub)
    {
        _db = db;
        _sheetsService = sheetsService;
        _logger = logger;
        _hub = hub;
    }

    public async Task ExecuteAsync()
    {
        _logger.LogInformation("Starting SyncSheetsProgressJob");

        var activeTasks = await _db.TestingTasks
            .Include(t => t.Progress)
            .Where(t => t.IsActive && !string.IsNullOrEmpty(t.GoogleSheetsUrl))
            .ToListAsync();

        foreach (var task in activeTasks)
        {
            var sheetId = _sheetsService.ExtractSpreadsheetId(task.GoogleSheetsUrl);
            if (string.IsNullOrEmpty(sheetId)) continue;

            try
            {
                var (total, ok, notOk, belum) = await _sheetsService.ReadSheetProgressAsync(sheetId, "");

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
            }
            catch (Exception ex)
            {
                if (task.Progress != null)
                {
                    task.Progress.LastErrorMessage = ex.Message;
                    task.Progress.LastSyncAt = DateTime.Now;
                }
                _logger.LogWarning("Failed to sync task {TaskId}: {Error}", task.Id, ex.Message);
            }
        }

        await _db.SaveChangesAsync();

        // Broadcast updated summary to all connected SignalR clients
        var allProgresses = await _db.TestingProgresses.ToListAsync();
        var allTotal = allProgresses.Sum(p => p.TotalTestCase);
        var allOk = allProgresses.Sum(p => p.OkCount);
        var allNotOk = allProgresses.Sum(p => p.NotOkCount);
        var allBelum = allProgresses.Sum(p => p.BelumDitestCount);
        var overallProgress = allTotal > 0 ? Math.Round((double)allOk / allTotal * 100, 2) : 0;
        var summaryDto = new ProgressSummaryDto(allTotal, allOk, allNotOk, allBelum, overallProgress);
        await _hub.Clients.All.SendAsync("ProgressUpdated", summaryDto);

        _logger.LogInformation("Completed SyncSheetsProgressJob");
    }
}

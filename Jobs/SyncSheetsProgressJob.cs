using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.Services;

namespace TestCaseMS.Jobs;

public class SyncSheetsProgressJob
{
    private readonly ApplicationDbContext _db;
    private readonly GoogleSheetsService _sheetsService;
    private readonly ILogger<SyncSheetsProgressJob> _logger;

    public SyncSheetsProgressJob(ApplicationDbContext db, GoogleSheetsService sheetsService, ILogger<SyncSheetsProgressJob> logger)
    {
        _db = db;
        _sheetsService = sheetsService;
        _logger = logger;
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
        _logger.LogInformation("Completed SyncSheetsProgressJob");
    }
}

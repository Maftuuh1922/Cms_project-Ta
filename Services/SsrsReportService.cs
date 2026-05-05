using System.Data;
using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Reporting.NETCore;
using TestCaseMS.Data;
using TestCaseMS.Models;

namespace TestCaseMS.Services;

/// <summary>
/// Renders RDL reports locally using ReportViewerCore.
/// Queries data from the database, feeds it into the RDL DataSet,
/// and outputs PNG or PDF bytes.
/// </summary>
public class SsrsReportService
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;

    public SsrsReportService(ApplicationDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    // ─── Task Summary (Pie Chart) ─────────────────────────────────

    public async Task<byte[]> RenderTaskSummaryAsync(string format, DateTime? startDate, DateTime? endDate, string? internId)
    {
        var query = _db.Tasks.AsQueryable();
        if (startDate.HasValue)
            query = query.Where(t => t.CreatedAt >= startDate.Value.Date);
        if (endDate.HasValue)
            query = query.Where(t => t.CreatedAt <= endDate.Value.Date.AddDays(1));
        if (!string.IsNullOrEmpty(internId))
            query = query.Where(t => t.AssignedToId == internId);

        var tasks = await query.ToListAsync();

        var statusGroups = tasks
            .GroupBy(t => t.Status)
            .Select(g => new
            {
                StatusName = StatusLabel(g.Key),
                Count = g.Count(),
            })
            .ToList();

        int total = statusGroups.Sum(x => x.Count);

        // Build DataTable matching RDL DataSet1 fields
        var dt = new DataTable("DataSet1");
        dt.Columns.Add("StatusName", typeof(string));
        dt.Columns.Add("Count", typeof(int));
        dt.Columns.Add("Percentage", typeof(string));

        foreach (var g in statusGroups)
        {
            double pct = total > 0 ? Math.Round(g.Count * 100.0 / total, 1) : 0;
            dt.Rows.Add(g.StatusName, g.Count, $"{pct}%");
        }

        // Ensure at least one row so report renders
        if (dt.Rows.Count == 0)
            dt.Rows.Add("Tidak Ada Data", 0, "0%");

        return RenderReport("TaskSummary.rdl", "DataSet1", dt, format);
    }

    // ─── Intern Progress (Bar Chart) ──────────────────────────────

    public async Task<byte[]> RenderInternProgressAsync(string format, DateTime? startDate, DateTime? endDate, string? internId)
    {
        var taskQuery = _db.Tasks.Include(t => t.AssignedTo).AsQueryable();
        if (startDate.HasValue)
            taskQuery = taskQuery.Where(t => t.CreatedAt >= startDate.Value.Date);
        if (endDate.HasValue)
            taskQuery = taskQuery.Where(t => t.CreatedAt <= endDate.Value.Date.AddDays(1));
        if (!string.IsNullOrEmpty(internId))
            taskQuery = taskQuery.Where(t => t.AssignedToId == internId);

        var tasks = await taskQuery.ToListAsync();

        var grouped = tasks
            .Where(t => t.AssignedTo != null)
            .GroupBy(t => new { t.AssignedTo!.FullName, t.Status })
            .Select(g => new
            {
                InternName = g.Key.FullName,
                StatusName = StatusLabel(g.Key.Status),
                Count = g.Count()
            })
            .OrderBy(x => x.InternName)
            .ThenBy(x => x.StatusName)
            .ToList();

        var dt = new DataTable("DataSet1");
        dt.Columns.Add("InternName", typeof(string));
        dt.Columns.Add("StatusName", typeof(string));
        dt.Columns.Add("Count", typeof(int));

        foreach (var g in grouped)
            dt.Rows.Add(g.InternName, g.StatusName, g.Count);

        if (dt.Rows.Count == 0)
            dt.Rows.Add("Tidak Ada Data", "-", 0);

        return RenderReport("InternProgress.rdl", "DataSet1", dt, format);
    }

    // ─── Weekly Trend (Line Chart) ────────────────────────────────

    public async Task<byte[]> RenderWeeklyTrendAsync(string format, DateTime? startDate, DateTime? endDate, string? internId)
    {
        var query = _db.Tasks.AsQueryable();
        if (startDate.HasValue)
            query = query.Where(t => t.CreatedAt >= startDate.Value.Date);
        if (endDate.HasValue)
            query = query.Where(t => t.CreatedAt <= endDate.Value.Date.AddDays(1));
        if (!string.IsNullOrEmpty(internId))
            query = query.Where(t => t.AssignedToId == internId);

        var tasks = await query.ToListAsync();

        // Group by ISO week
        var culture = CultureInfo.GetCultureInfo("id-ID");
        var calendar = culture.Calendar;

        var weekGroups = tasks
            .GroupBy(t =>
            {
                var weekNum = calendar.GetWeekOfYear(t.CreatedAt, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
                return new { t.CreatedAt.Year, Week = weekNum };
            })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Week)
            .Select(g => new
            {
                WeekLabel = $"W{g.Key.Week} ({g.Key.Year})",
                Created = g.Count(),
                Completed = g.Count(t => t.Status == Models.TaskStatus.Done)
            })
            .ToList();

        var dt = new DataTable("DataSet1");
        dt.Columns.Add("WeekLabel", typeof(string));
        dt.Columns.Add("Created", typeof(int));
        dt.Columns.Add("Completed", typeof(int));

        foreach (var w in weekGroups)
            dt.Rows.Add(w.WeekLabel, w.Created, w.Completed);

        if (dt.Rows.Count == 0)
            dt.Rows.Add("Tidak Ada Data", 0, 0);

        return RenderReport("WeeklyTrend.rdl", "DataSet1", dt, format);
    }

    // ─── Core render engine ───────────────────────────────────────

    private byte[] RenderReport(string rdlFileName, string dataSetName, DataTable data, string format)
    {
        var rdlPath = Path.Combine(_env.ContentRootPath, "ReportDefinitions", rdlFileName);

        using var report = new LocalReport();
        using var rdlStream = new FileStream(rdlPath, FileMode.Open, FileAccess.Read);
        report.LoadReportDefinition(rdlStream);
        report.DataSources.Add(new ReportDataSource(dataSetName, data));

        // format = "PNG" or "PDF"
        string mimeType;
        string encoding;
        string fileNameExtension;

        if (format.Equals("PDF", StringComparison.OrdinalIgnoreCase))
        {
            var pdfBytes = report.Render("PDF", null, out mimeType, out encoding, out fileNameExtension, out _, out _);
            return pdfBytes;
        }
        else
        {
            // Render as EMF first (image format supported by ReportViewer), then return
            // ReportViewerCore supports IMAGE format with device info for PNG output
            var deviceInfo = @"<DeviceInfo>
                <OutputFormat>PNG</OutputFormat>
                <DpiX>150</DpiX>
                <DpiY>150</DpiY>
            </DeviceInfo>";

            var imgBytes = report.Render("Image", deviceInfo, out mimeType, out encoding, out fileNameExtension, out _, out _);
            return imgBytes;
        }
    }

    // ─── Helper ───────────────────────────────────────────────────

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

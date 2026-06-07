using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.Services;

namespace TestCaseMS.Controllers;

/// <summary>
/// Endpoint /api/sync-sheet
/// Dipanggil oleh Google Apps Script di setiap Google Sheet.
/// Mendukung:
///   - single_update : satu baris diedit (onEdit trigger)
///   - full_sync     : semua baris dikirim sekaligus (manual / onOpen)
/// </summary>
[ApiController]
[Route("api/sync-sheet")]
public class SyncSheetController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;
    private readonly NotificationService _notif;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<SyncSheetController> _logger;

    public SyncSheetController(
        ApplicationDbContext db,
        IConfiguration config,
        NotificationService notif,
        UserManager<ApplicationUser> userManager,
        ILogger<SyncSheetController> logger)
    {
        _db = db;
        _config = config;
        _notif = notif;
        _userManager = userManager;
        _logger = logger;
    }

    // ── POST /api/sync-sheet ───────────────────────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> Sync([FromBody] SyncSheetRequest body)
    {
        // 1. Validasi secret key
        var expectedSecret = _config["Webhook:Secret"];
        if (string.IsNullOrEmpty(body.Secret) || body.Secret != expectedSecret)
        {
            _logger.LogWarning("sync-sheet: invalid secret from modul={Modul}", body.Modul);
            return Unauthorized(new { ok = false, error = "Invalid secret" });
        }

        var log = new SheetSyncLog
        {
            Modul      = body.Modul ?? "unknown",
            SyncType   = body.Type  ?? "unknown",
            ReceivedAt = DateTime.Now,
            SheetSyncedAt = body.SyncedAt.HasValue ? body.SyncedAt.Value.ToLocalTime() : null
        };

        try
        {
            // Normalkan data masuk jadi List<SheetRow>
            var rows = ParseRows(body);

            if (body.Type == "single_update")
            {
                var row = rows.FirstOrDefault();
                if (row != null)
                {
                    var (inserted, updated) = await UpsertRowAsync(row);
                    log.RowsProcessed = 1;
                    log.RowsInserted  = inserted;
                    log.RowsUpdated   = updated;
                    log.NotifSent     = await HandleNotificationsAsync(row);
                }
            }
            else if (body.Type == "full_sync")
            {
                int ins = 0, upd = 0, notifCount = 0;
                foreach (var row in rows)
                {
                    var (i, u) = await UpsertRowAsync(row);
                    ins += i; upd += u;
                    notifCount += await HandleNotificationsAsync(row);
                }
                log.RowsProcessed = rows.Count;
                log.RowsInserted  = ins;
                log.RowsUpdated   = upd;
                log.NotifSent     = notifCount;
            }

            log.Success = true;
            _db.SheetSyncLogs.Add(log);
            await _db.SaveChangesAsync();

            _logger.LogInformation(
                "sync-sheet OK: modul={Modul} type={Type} rows={Rows} ins={Ins} upd={Upd}",
                log.Modul, log.SyncType, log.RowsProcessed, log.RowsInserted, log.RowsUpdated);

            return Ok(new
            {
                ok = true,
                modul = log.Modul,
                type  = log.SyncType,
                rows_processed = log.RowsProcessed,
                rows_inserted  = log.RowsInserted,
                rows_updated   = log.RowsUpdated,
                notif_sent     = log.NotifSent
            });
        }
        catch (Exception ex)
        {
            log.Success      = false;
            log.ErrorMessage = ex.Message;
            _db.SheetSyncLogs.Add(log);

            try { await _db.SaveChangesAsync(); } catch { /* jangan crash saat error logging */ }

            _logger.LogError(ex, "sync-sheet ERROR: modul={Modul}", log.Modul);
            return StatusCode(500, new { ok = false, error = ex.Message });
        }
    }

    // ── UPSERT satu baris ke TestCaseRows ─────────────────────────────────────
    private async Task<(int inserted, int updated)> UpsertRowAsync(SheetRow row)
    {
        // Cari TestingTask yang namanya cocok dengan modul dari Sheet
        var task = await FindOrCreateTaskAsync(row.Modul);
        if (task == null) return (0, 0);

        // Cari baris yang sudah ada (match by case_id = RowNumber dalam task ini)
        var existing = await _db.TestCaseRows
            .FirstOrDefaultAsync(r => r.TestingTaskId == task.Id && r.RowNumber == row.CaseId);

        if (existing == null)
        {
            // INSERT
            var newRow = new TestCaseRow
            {
                TestingTaskId  = task.Id,
                RowNumber      = row.CaseId  ?? string.Empty,
                Title          = row.Skenario ?? row.CaseId ?? string.Empty,
                ExpectedResult = row.ExpectedResult ?? string.Empty,
                Status         = NormalizeStatus(row.Status),
                ActualResult   = row.Keterangan,
                TestedAt       = row.Status is "OK" or "NOT OK" ? DateTime.Now : null
            };
            _db.TestCaseRows.Add(newRow);
            await RecalcProgressAsync(task);
            return (1, 0);
        }
        else
        {
            // UPDATE — hanya field yang bisa berubah dari Sheet
            existing.Status       = NormalizeStatus(row.Status);
            existing.ActualResult = row.Keterangan ?? existing.ActualResult;
            if (!string.IsNullOrEmpty(row.Skenario))     existing.Title          = row.Skenario;
            if (!string.IsNullOrEmpty(row.ExpectedResult)) existing.ExpectedResult = row.ExpectedResult;
            if (existing.Status != "Pending")             existing.TestedAt       = DateTime.Now;

            await RecalcProgressAsync(task);
            return (0, 1);
        }
    }

    // ── Hitung ulang TestingProgress setelah perubahan ────────────────────────
    private async Task RecalcProgressAsync(TestingTask task)
    {
        // Ambil semua baris task ini (termasuk yang baru ditambahkan tapi belum SaveChanges)
        var allRows = _db.TestCaseRows.Local
            .Where(r => r.TestingTaskId == task.Id)
            .ToList();

        // Jika belum ada di Local, ambil dari DB
        if (!allRows.Any())
        {
            allRows = await _db.TestCaseRows
                .Where(r => r.TestingTaskId == task.Id)
                .ToListAsync();
        }

        int total   = allRows.Count;
        int ok      = allRows.Count(r => r.Status == "OK");
        int notOk   = allRows.Count(r => r.Status == "NOT OK");
        int pending = allRows.Count(r => r.Status == "Pending");
        double pct  = total > 0 ? Math.Round((double)ok / total * 100, 2) : 0;

        if (task.Progress == null)
        {
            var prog = new TestingProgress
            {
                TestingTaskId     = task.Id,
                SubModuleCode     = task.SubModuleCode,
                TotalTestCase     = total,
                OkCount           = ok,
                NotOkCount        = notOk,
                BelumDitestCount  = pending,
                ProgressPercent   = pct,
                LastSyncAt        = DateTime.Now
            };
            _db.TestingProgresses.Add(prog);
            task.Progress = prog;
        }
        else
        {
            task.Progress.TotalTestCase    = total;
            task.Progress.OkCount          = ok;
            task.Progress.NotOkCount       = notOk;
            task.Progress.BelumDitestCount = pending;
            task.Progress.ProgressPercent  = pct;
            task.Progress.LastSyncAt       = DateTime.Now;
        }
    }

    // ── Cari TestingTask by nama modul, buat baru jika belum ada ──────────────
    private async Task<TestingTask?> FindOrCreateTaskAsync(string? modulName)
    {
        if (string.IsNullOrWhiteSpace(modulName)) return null;

        var task = await _db.TestingTasks
            .Include(t => t.Progress)
            .FirstOrDefaultAsync(t =>
                t.Title == modulName || t.SubModuleCode == modulName);

        if (task != null) return task;

        // Auto-create task baru dari Sheet jika belum ada
        // (admin bisa edit detail lengkapnya nanti dari UI)
        var code = modulName.Split(new[]{' ','-','/'}, StringSplitOptions.RemoveEmptyEntries)
                            .FirstOrDefault()?.ToUpper() ?? "SHEET";
        if (code.Length > 10) code = code[..10];

        // Cari admin pertama sebagai placeholder AssignedById
        var admin = await _userManager.GetUsersInRoleAsync("Admin");
        var adminId = admin.FirstOrDefault()?.Id ?? string.Empty;

        task = new TestingTask
        {
            Title            = modulName,
            SubModuleCode    = code,
            ParentModuleCode = code.Split('.')[0],
            GoogleSheetsUrl  = string.Empty,  // diisi manual oleh admin
            ReadyStatus      = "Pending",
            IsActive         = true,
            CreatedAt        = DateTime.Now,
            AssignedById     = adminId,
            Deadline         = DateTime.Now.AddMonths(1)
        };

        _db.TestingTasks.Add(task);
        await _db.SaveChangesAsync(); // Perlu Id dulu sebelum bisa tambah TestCaseRows
        return task;
    }

    // ── Kirim notifikasi untuk NOT OK dan Perlu Konfirmasi ────────────────────
    private async Task<int> HandleNotificationsAsync(SheetRow row)
    {
        int count = 0;

        if (row.Status?.Trim().ToUpper() is "NOT OK" or "NOTOK" or "NOT_OK")
        {
            // Notifikasi ke PIC (jika nama PIC terdaftar di sistem)
            if (!string.IsNullOrWhiteSpace(row.PicPl))
            {
                var pic = await _userManager.Users.FirstOrDefaultAsync(u =>
                    u.IsActive && (
                        (u.FullName != null && u.FullName.Contains(row.PicPl, StringComparison.OrdinalIgnoreCase)) ||
                        (u.Email    != null && u.Email.Contains(row.PicPl, StringComparison.OrdinalIgnoreCase))
                    ));

                if (pic != null)
                {
                    await _notif.CreateAsync(
                        pic.Id,
                        $"🐛 Bug ditemukan: [{row.Modul}] Case {row.CaseId} — {row.Keterangan}",
                        $"/IssueLog/Index");
                    count++;
                }
            }

            // Notifikasi ke semua Admin jika PIC tidak ditemukan
            if (count == 0)
            {
                var admins = await _userManager.GetUsersInRoleAsync("Admin");
                foreach (var admin in admins.Where(a => a.IsActive))
                {
                    await _notif.CreateAsync(
                        admin.Id,
                        $"🐛 [Sheet Sync] NOT OK: [{row.Modul}] Case {row.CaseId} — {row.Keterangan}",
                        $"/IssueLog/Index");
                    count++;
                }
            }
        }

        // Notifikasi untuk "Perlu Konfirmasi ke PKTG"
        if (!string.IsNullOrWhiteSpace(row.PerluKonfirmasi) &&
            (row.PerluKonfirmasi.Trim().Equals("Ya",  StringComparison.OrdinalIgnoreCase) ||
             row.PerluKonfirmasi.Trim().Equals("Iya", StringComparison.OrdinalIgnoreCase) ||
             row.PerluKonfirmasi.Trim().Equals("Yes", StringComparison.OrdinalIgnoreCase)))
        {
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            foreach (var admin in admins.Where(a => a.IsActive))
            {
                await _notif.CreateAsync(
                    admin.Id,
                    $"⚠️ Perlu konfirmasi PKTG: [{row.Modul}] Case {row.CaseId} — {row.Skenario}",
                    $"/QEProject/Index");
                count++;
            }
        }

        return count;
    }

    // ── Normalkan status dari berbagai format Sheet ────────────────────────────
    private static string NormalizeStatus(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Pending";
        var s = raw.Trim().ToUpperInvariant();
        return s switch
        {
            "OK"     or "OKE"  or "PASS" or "TRUE"  or "BENAR"  => "OK",
            "NOT OK" or "NOTOK" or "NOT_OK" or "FAIL" or "FAILED"
                     or "FALSE" or "SALAH"                       => "NOT OK",
            _                                                    => "Pending"
        };
    }

    // ── Parse body Apps Script ke List<SheetRow> ──────────────────────────────
    private static List<SheetRow> ParseRows(SyncSheetRequest body)
    {
        var rows = new List<SheetRow>();
        if (body.Data is null || !body.Data.HasValue) return rows;
        var dataEl = body.Data.Value;

        // Apps Script bisa kirim object tunggal (single_update) atau array (full_sync)
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        try
        {
            if (dataEl.ValueKind == JsonValueKind.Array)
            {
                var items = dataEl.Deserialize<List<Dictionary<string, JsonElement>>>(opts);
                rows = items?.Select(MapRow).Where(r => r != null).Cast<SheetRow>().ToList() ?? [];
            }
            else if (dataEl.ValueKind == JsonValueKind.Object)
            {
                var item = dataEl.Deserialize<Dictionary<string, JsonElement>>(opts);
                if (item != null)
                {
                    var row = MapRow(item);
                    if (row != null) rows.Add(row);
                }
            }
        }
        catch { /* abaikan parse error, rows tetap kosong */ }

        return rows;
    }

    private static SheetRow? MapRow(Dictionary<string, JsonElement>? d)
    {
        if (d == null) return null;

        var ciDict = new Dictionary<string, JsonElement>(d, StringComparer.OrdinalIgnoreCase);

        static string? Str(Dictionary<string, JsonElement> dict, params string[] keys)
        {
            foreach (var k in keys)
            {
                if (dict.TryGetValue(k, out var v))
                {
                    return v.ValueKind switch
                    {
                        JsonValueKind.Null => null,
                        JsonValueKind.Undefined => null,
                        JsonValueKind.String => v.GetString()?.Trim(),
                        JsonValueKind.Number => v.GetRawText()?.Trim(),
                        JsonValueKind.True => "true",
                        JsonValueKind.False => "false",
                        _ => v.ToString()?.Trim()
                    };
                }
            }
            return null;
        }

        var caseId = Str(ciDict, "case_id", "caseId", "CaseID", "no", "No");
        if (string.IsNullOrWhiteSpace(caseId)) return null;

        return new SheetRow
        {
            CaseId          = caseId,
            Modul           = Str(ciDict, "modul",           "Modul")           ?? "",
            Submodul        = Str(ciDict, "submodul",         "Submodul")        ?? "",
            Skenario        = Str(ciDict, "skenario",         "Skenario")        ?? "",
            ExpectedResult  = Str(ciDict, "expected_result",  "ExpectedResult")  ?? "",
            PicPl           = Str(ciDict, "pic_pl",           "PicPl")           ?? "",
            TesterName      = Str(ciDict, "tester_name",      "TesterName")      ?? "",
            TestDate        = Str(ciDict, "test_date",         "TestDate"),
            Status          = Str(ciDict, "status",           "Status")          ?? "",
            Keterangan      = Str(ciDict, "keterangan",       "Keterangan"),
            PerluKonfirmasi = Str(ciDict, "perlu_konfirmasi", "PerluKonfirmasi"),
            TimeStart       = Str(ciDict, "time_start",       "TimeStart"),
            TimeEnd         = Str(ciDict, "time_end",         "TimeEnd"),
            TimeDuration    = Str(ciDict, "time_duration",    "TimeDuration"),
        };
    }
}

// ── DTO Request dari Apps Script ──────────────────────────────────────────────
public class SyncSheetRequest
{
    [JsonPropertyName("secret")]
    public string? Secret { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }          // "single_update" | "full_sync"

    [JsonPropertyName("modul")]
    public string? Modul { get; set; }

    [JsonPropertyName("data")]
    public JsonElement? Data { get; set; }      // object atau array (nullable)

    [JsonPropertyName("synced_at")]
    public DateTime? SyncedAt { get; set; }
}

// ── Representasi satu baris test case yang sudah dinormalisasi ────────────────
public class SheetRow
{
    public string? CaseId          { get; set; }
    public string? Modul           { get; set; }
    public string? Submodul        { get; set; }
    public string? Skenario        { get; set; }
    public string? ExpectedResult  { get; set; }
    public string? PicPl           { get; set; }
    public string? TesterName      { get; set; }
    public string? TestDate        { get; set; }
    public string? Status          { get; set; }
    public string? Keterangan      { get; set; }
    public string? PerluKonfirmasi { get; set; }
    public string? TimeStart       { get; set; }
    public string? TimeEnd         { get; set; }
    public string? TimeDuration    { get; set; }
}

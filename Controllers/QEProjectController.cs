using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.Services;
using ClosedXML.Excel;
using System.IO;

namespace TestCaseMS.Controllers;

[Authorize]
public class QEProjectController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly GoogleDriveService _driveService;
    private readonly GoogleDocsParserService _docsParser;
    private readonly IWebHostEnvironment _env;

    public QEProjectController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        GoogleDriveService driveService,
        GoogleDocsParserService docsParser,
        IWebHostEnvironment env)
    {
        _db = db;
        _userManager = userManager;
        _driveService = driveService;
        _docsParser = docsParser;
        _env = env;
    }

    // ── LIST ─────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Index()
    {
        var projects = await _db.QEProjects
            .Include(p => p.CreatedBy)
            .Include(p => p.TestingTasks).ThenInclude(t => t.Progress)
            .Include(p => p.TestingTasks).ThenInclude(t => t.AssignedTo)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
        return View(projects);
    }

    // ── DETAIL ────────────────────────────────────────────────────────────────
    public async Task<IActionResult> Detail(int id)
    {
        var project = await _db.QEProjects
            .Include(p => p.CreatedBy)
            .Include(p => p.TestingTasks).ThenInclude(t => t.Progress)
            .Include(p => p.TestingTasks).ThenInclude(t => t.AssignedTo)
            .Include(p => p.TestingTasks).ThenInclude(t => t.PIC)
            .Include(p => p.TestingTasks).ThenInclude(t => t.IssueLogs)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project == null) return NotFound();

        var availableTasks = await _db.TestingTasks
            .Include(t => t.AssignedTo)
            .Include(t => t.Progress)
            .Where(t => t.QEProjectId == null && t.IsActive)
            .OrderBy(t => t.SubModuleCode)
            .ToListAsync();

        ViewBag.AvailableTasks = availableTasks;
        ViewBag.AllUsers = await _db.Users.Where(u => u.IsActive).OrderBy(u => u.FullName).ToListAsync();
        return View(project);
    }

    // ── CREATE ────────────────────────────────────────────────────────────────
    [Authorize(Roles = "Admin")]
    public IActionResult Create()
        => View(new QEProject { StartDate = DateTime.Now, Deadline = DateTime.Now.AddMonths(3) });

    [HttpPost, Authorize(Roles = "Admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(QEProject model)
    {
        ModelState.Remove(nameof(model.CreatedBy));
        ModelState.Remove(nameof(model.CreatedById));
        ModelState.Remove(nameof(model.TestingTasks));
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        model.CreatedById = user.Id;
        model.CreatedAt   = DateTime.Now;
        _db.QEProjects.Add(model);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Proyek \"{model.Name}\" berhasil dibuat.";
        return RedirectToAction(nameof(Detail), new { id = model.Id });
    }

    // ── EDIT ──────────────────────────────────────────────────────────────────
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int id)
    {
        var p = await _db.QEProjects.FindAsync(id);
        if (p == null) return NotFound();
        return View(p);
    }

    [HttpPost, Authorize(Roles = "Admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, QEProject model)
    {
        if (id != model.Id) return BadRequest();
        ModelState.Remove(nameof(model.CreatedBy));
        ModelState.Remove(nameof(model.CreatedById));
        ModelState.Remove(nameof(model.TestingTasks));
        if (!ModelState.IsValid) return View(model);

        var existing = await _db.QEProjects.FindAsync(id);
        if (existing == null) return NotFound();

        existing.Name           = model.Name;
        existing.Description    = model.Description;
        existing.Client         = model.Client;
        existing.Status         = model.Status;
        existing.StartDate      = model.StartDate;
        existing.Deadline       = model.Deadline;
        existing.DriveFolderUrl = model.DriveFolderUrl;

        await _db.SaveChangesAsync();
        TempData["Success"] = "Proyek berhasil diperbarui.";
        return RedirectToAction(nameof(Detail), new { id = existing.Id });
    }

    // ── DELETE ────────────────────────────────────────────────────────────────
    [HttpPost, Authorize(Roles = "Admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await _db.QEProjects.FindAsync(id);
        if (p == null) return NotFound();

        var tasks = await _db.TestingTasks.Where(t => t.QEProjectId == id).ToListAsync();
        foreach (var t in tasks) t.QEProjectId = null;

        _db.QEProjects.Remove(p);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Proyek \"{p.Name}\" berhasil dihapus.";
        return RedirectToAction(nameof(Index));
    }

    // ── LINK TASKS ────────────────────────────────────────────────────────────
    [HttpPost, Authorize(Roles = "Admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkTasks(int id, List<int> taskIds)
    {
        if (taskIds == null || taskIds.Count == 0)
        {
            TempData["Error"] = "Pilih minimal satu tugas.";
            return RedirectToAction(nameof(Detail), new { id });
        }
        var tasks = await _db.TestingTasks.Where(t => taskIds.Contains(t.Id)).ToListAsync();
        foreach (var t in tasks) t.QEProjectId = id;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{tasks.Count} modul berhasil ditambahkan.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── UNLINK TASK ───────────────────────────────────────────────────────────
    [HttpPost, Authorize(Roles = "Admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> UnlinkTask(int id, int taskId)
    {
        var task = await _db.TestingTasks.FindAsync(taskId);
        if (task != null)
        {
            var subCode = task.SubModuleCode;
            // Unlink semua tasks dalam subgroup yang sama agar tidak ada yatim
            var siblings = await _db.TestingTasks
                .Where(t => t.QEProjectId == id && t.SubModuleCode == subCode)
                .ToListAsync();
            foreach (var t in siblings) t.QEProjectId = null;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Modul '{subCode}' ({siblings.Count} tugas) dilepas dari proyek.";
        }
        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── ASSIGN TASK (legacy) ──────────────────────────────────────────────────
    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> AssignTask(int projectId, int taskId)
    {
        var task = await _db.TestingTasks.FindAsync(taskId);
        if (task == null) return NotFound();
        task.QEProjectId = projectId;
        await _db.SaveChangesAsync();
        return Ok(new { ok = true });
    }

    // ── AJAX: LIST DRIVE FILES ────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> GetDriveFiles(int id)
    {
        var project = await _db.QEProjects.FindAsync(id);
        if (project == null || string.IsNullOrEmpty(project.DriveFolderUrl))
            return Json(new { success = false, message = "Folder Drive tidak dikonfigurasi di proyek ini." });

        var folderId = _driveService.ExtractFolderId(project.DriveFolderUrl);
        if (string.IsNullOrEmpty(folderId))
            return Json(new { success = false, message = "URL folder Drive tidak valid." });

        try
        {
            var files = await _driveService.ListFilesAsync(folderId);
            return Json(new { success = true, files });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    // ── AJAX: GET DOC OUTLINE ─────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> GetDocOutline(string url)
    {
        if (string.IsNullOrEmpty(url))
            return Json(new { success = false, message = "URL kosong." });

        var outline = await _docsParser.ParseOutlineAsync(url);
        return Json(outline);
    }

    // ── AJAX: SAVE DOCS URL TO TASK ───────────────────────────────────────────
    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> SaveDocsUrl(int taskId, string docsUrl)
    {
        var task = await _db.TestingTasks.FindAsync(taskId);
        if (task == null) return NotFound();
        task.GoogleDocsUrl = docsUrl;
        await _db.SaveChangesAsync();
        return Ok(new { ok = true });
    }

    // ── AUTO GENERATE MODULES FROM DRIVE ──────────────────────────────────────
    [HttpPost, Authorize(Roles = "Admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> AutoGenerateModules(int id)
    {
        var project = await _db.QEProjects.Include(p => p.TestingTasks).FirstOrDefaultAsync(p => p.Id == id);
        if (project == null || string.IsNullOrEmpty(project.DriveFolderUrl))
        {
            TempData["Error"] = "Proyek tidak ditemukan atau Folder Drive belum diatur.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        var folderId = _driveService.ExtractFolderId(project.DriveFolderUrl);
        if (string.IsNullOrEmpty(folderId))
        {
            TempData["Error"] = "URL Folder Drive tidak valid.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        try
        {
            var files = await _driveService.ListFilesAsync(folderId);
            // Ambil file Sheets dan Excel
            var sheetFiles = files.Where(f => f.FileType == "Google Sheets" || f.FileType == "Excel").ToList();
            
            int addedCount = 0;
            int convertedCount = 0;
            int failedConvertCount = 0;
            var currentUser = await _userManager.GetUserAsync(User);

            foreach (var file in sheetFiles)
            {
                // Cek apakah URL ini sudah ada di project ini
                bool exists = project.TestingTasks.Any(t => t.GoogleSheetsUrl != null && t.GoogleSheetsUrl.Contains(file.Id));
                if (exists) continue;

                // Coba tebak SubModuleCode dari nama file (Ambil kata pertama, maksimal 10 huruf)
                string code = file.Name.Split(new[] { ' ', '_', '-' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToUpper() ?? "MOD";
                if (code.Length > 10) code = code.Substring(0, 10);

                // Jika file Excel, lakukan konversi
                string finalUrl = file.WebUrl;
                string finalName = file.Name;
                
                if (file.FileType == "Excel")
                {
                    try
                    {
                        string? convertedUrl = await _driveService.ConvertExcelToGoogleSheetsAsync(file.Id, file.Name, folderId);
                        if (!string.IsNullOrEmpty(convertedUrl))
                        {
                            finalUrl = convertedUrl;
                            finalName = file.Name.Replace(".xlsx", "").Replace(".xls", "");
                            convertedCount++;
                        }
                    }
                    catch (Exception)
                    {
                        failedConvertCount++;
                        continue; // Lewati jika gagal convert
                    }
                }

                var newTask = new TestingTask
                {
                    Title = finalName,
                    SubModuleCode = code,
                    ParentModuleCode = code.Split('.')[0],
                    GoogleSheetsUrl = finalUrl,
                    QEProjectId = project.Id,
                    ReadyStatus = "Pending", // Selalu buat sebagai DRAFT
                    IsActive = true,
                    CreatedAt = DateTime.Now,
                    PICId = currentUser?.Id,
                    AssignedById = currentUser?.Id ?? "",
                    Deadline = project.Deadline
                };

                _db.TestingTasks.Add(newTask);
                addedCount++;
            }

            if (addedCount > 0)
            {
                await _db.SaveChangesAsync();
                string msg = $"Berhasil men-generate {addedCount} modul baru dari Google Drive!";
                if (convertedCount > 0) msg += $" (Termasuk otomatis convert {convertedCount} file Excel ke Google Sheets).";
                if (failedConvertCount > 0) msg += $" (Gagal mengkonversi {failedConvertCount} file Excel, pastikan Folder di-share dengan akses Editor).";
                TempData["Success"] = msg;
            }
            else
            {
                TempData["Success"] = "Tidak ada file baru yang ditemukan atau dikonversi.";
            }
        }
        catch (Exception ex)
        {
            TempData["Error"] = "Gagal membaca Google Drive: " + ex.Message;
        }

        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> UploadAndGenerate(int id, List<IFormFile> excelFiles)
    {
        var project = await _db.QEProjects.Include(p => p.TestingTasks).FirstOrDefaultAsync(p => p.Id == id);
        if (project == null) return NotFound();

        if (excelFiles == null || !excelFiles.Any())
        {
            TempData["Error"] = "Tidak ada file yang dipilih untuk di-upload.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        int successCount = 0;
        int failCount = 0;
        string lastError = "";
        var currentUser = await _userManager.GetUserAsync(User);

        int documentCount = 0;
        int rowCount = 0;

        string uploadFolder = Path.Combine(_env.WebRootPath, "uploads", "QEProjects", id.ToString());
        if (!Directory.Exists(uploadFolder))
        {
            Directory.CreateDirectory(uploadFolder);
        }

        foreach (var file in excelFiles)
        {
            if (file.Length > 0)
            {
                try
                {
                    bool isExcel = file.FileName.EndsWith(".xlsx") || file.FileName.EndsWith(".xls") || file.FileName.EndsWith(".csv");
                    
                    // Always save the physical file locally
                    string safeFileName = Path.GetFileName(file.FileName);
                    string filePath = Path.Combine(uploadFolder, safeFileName);
                    
                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await file.CopyToAsync(fileStream);
                    }
                    
                    string localUrl = $"/uploads/QEProjects/{id}/{safeFileName}";

                    if (isExcel)
                    {
                        string code = file.FileName.Split(new[] { ' ', '_', '-' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToUpper() ?? "MOD";
                        if (code.Length > 10) code = code.Substring(0, 10);
                        if (code.EndsWith(".XLSX")) code = code.Replace(".XLSX", "");
                        if (code.EndsWith(".XLS")) code = code.Replace(".XLS", "");

                        string? resolvedPicId = await AutoResolvePICAsync(file.FileName, code, project.Id);
                        var newTask = new TestingTask
                        {
                            Title = file.FileName.Replace(".xlsx", "").Replace(".xls", "").Replace(".csv", ""),
                            SubModuleCode = code,
                            ParentModuleCode = code.Split('.')[0],
                            GoogleSheetsUrl = localUrl, // use localUrl here so they can download if needed
                            QEProjectId = project.Id,
                            ReadyStatus = "Pending",
                            IsActive = true,
                            CreatedAt = DateTime.Now,
                            PICId = resolvedPicId,
                            AssignedById = currentUser?.Id ?? "",
                            Deadline = project.Deadline
                        };
                        _db.TestingTasks.Add(newTask);
                        await _db.SaveChangesAsync(); // Save to get TestingTask ID
                        successCount++;

                        // Parse the Excel file to generate TestCaseRows
                        using (var workbook = new XLWorkbook(filePath))
                        {
                            var worksheet = workbook.Worksheets.FirstOrDefault();
                            if (worksheet != null)
                            {
                                var rowsUsed = worksheet.RowsUsed().ToList();
                                int rowIndex = 0;
                                foreach (var row in rowsUsed)
                                {
                                    rowIndex++;
                                    // Skip header row
                                    if (rowIndex == 1) continue;

                                    // Kolom B = Skenario / Test Case
                                    string title = GetCellValue(row.Cell(2));
                                    if (string.IsNullOrWhiteSpace(title)) continue; // skip empty rows

                                    // Kolom A = No / RowNumber
                                    string rowNum = GetCellValue(row.Cell(1));
                                    if (string.IsNullOrWhiteSpace(rowNum)) rowNum = (rowIndex - 1).ToString();

                                    // Kolom C = Expected Result (bisa berupa teks atau nominal angka)
                                    string expected = GetCellValue(row.Cell(3));

                                    var tcRow = new TestCaseRow
                                    {
                                        TestingTaskId = newTask.Id,
                                        RowNumber = rowNum,
                                        Title = title,
                                        ExpectedResult = expected,
                                        Status = "Pending"
                                    };
                                    _db.TestCaseRows.Add(tcRow);
                                    rowCount++;
                                }
                            }
                        }
                    }
                    else
                    {
                        // Save general document info to DB
                        var newDoc = new Document
                        {
                            Title = file.FileName,
                            OriginalFileName = file.FileName,
                            FileSize = file.Length,
                            LinkUrl = localUrl,
                            Type = "File",
                            Category = DocumentCategory.Lainnya,
                            UploadedById = currentUser?.Id ?? "",
                            CreatedAt = DateTime.Now,
                            IsPublic = true
                        };
                        _db.Documents.Add(newDoc);
                        documentCount++;
                    }
                }
                catch (Exception ex)
                {
                    failCount++;
                    lastError = ex.Message;
                }
            }
        }

        if (successCount > 0 || documentCount > 0)
        {
            await _db.SaveChangesAsync();
            string msg = $"Berhasil memproses: {successCount} Modul ({rowCount} Skenario) dan {documentCount} Dokumen Umum!";
            if (failCount > 0) msg += $" ({failCount} file gagal di-upload: {lastError}).";
            TempData["Success"] = msg;
        }
        else
        {
            TempData["Error"] = $"Semua file gagal di-upload. Error: {lastError}";
        }

        return RedirectToAction(nameof(Detail), new { id });
    }

    // ── RE-PARSE EXCEL (perbaiki data TestCaseRows yang sudah salah) ──────────
    [HttpPost, Authorize(Roles = "Admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ReparseExcel(int id, int taskId)
    {
        var task = await _db.TestingTasks
            .Include(t => t.TestCaseRows)
            .FirstOrDefaultAsync(t => t.Id == taskId && t.QEProjectId == id);

        if (task == null) return NotFound();

        // Cari file Excel lokal berdasarkan GoogleSheetsUrl (localUrl)
        if (string.IsNullOrEmpty(task.GoogleSheetsUrl) || !task.GoogleSheetsUrl.StartsWith("/uploads/"))
        {
            TempData["Error"] = "File Excel lokal tidak ditemukan untuk modul ini.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        string filePath = Path.Combine(_env.WebRootPath, task.GoogleSheetsUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(filePath))
        {
            TempData["Error"] = $"File tidak ditemukan di server: {task.GoogleSheetsUrl}";
            return RedirectToAction(nameof(Detail), new { id });
        }

        try
        {
            // Hapus baris lama yang status-nya masih Pending (tidak hapus yang sudah di-test)
            var pendingRows = task.TestCaseRows.Where(r => r.Status == "Pending").ToList();
            _db.TestCaseRows.RemoveRange(pendingRows);

            int rowCount = 0;
            using (var workbook = new XLWorkbook(filePath))
            {
                var worksheet = workbook.Worksheets.FirstOrDefault();
                if (worksheet != null)
                {
                    var rowsUsed = worksheet.RowsUsed().ToList();
                    int rowIndex = 0;
                    var existingRowNumbers = task.TestCaseRows
                        .Where(r => r.Status != "Pending")
                        .Select(r => r.RowNumber)
                        .ToHashSet();

                    foreach (var row in rowsUsed)
                    {
                        rowIndex++;
                        if (rowIndex == 1) continue; // skip header

                        string title = GetCellValue(row.Cell(2));
                        if (string.IsNullOrWhiteSpace(title)) continue;

                        string rowNum = GetCellValue(row.Cell(1));
                        if (string.IsNullOrWhiteSpace(rowNum)) rowNum = (rowIndex - 1).ToString();

                        // Skip baris yang sudah ada dan sudah di-test
                        if (existingRowNumbers.Contains(rowNum)) continue;

                        string expected = GetCellValue(row.Cell(3));

                        _db.TestCaseRows.Add(new TestCaseRow
                        {
                            TestingTaskId = task.Id,
                            RowNumber = rowNum,
                            Title = title,
                            ExpectedResult = expected,
                            Status = "Pending"
                        });
                        rowCount++;
                    }
                }
            }

            await _db.SaveChangesAsync();
            TempData["Success"] = $"Re-parse berhasil: {rowCount} skenario diperbarui dari file Excel.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = "Gagal re-parse: " + ex.Message;
        }

        return RedirectToAction(nameof(Detail), new { id });
    }

    /// <summary>
    /// Membaca nilai cell ClosedXML secara robust:
    /// menangani tipe text, numeric (nominal/angka), date, boolean, formula.
    /// Mencegah hasil "0" saat cell berisi angka.
    /// </summary>
    private static string GetCellValue(ClosedXML.Excel.IXLCell cell)
    {
        if (cell == null || cell.IsEmpty()) return string.Empty;

        try
        {
            var dataType = cell.DataType;

            return dataType switch
            {
                ClosedXML.Excel.XLDataType.Text     => cell.GetString().Trim(),
                ClosedXML.Excel.XLDataType.Number   => cell.GetDouble().ToString("G"),
                ClosedXML.Excel.XLDataType.Boolean  => cell.GetBoolean().ToString(),
                ClosedXML.Excel.XLDataType.DateTime => cell.GetDateTime().ToString("yyyy-MM-dd HH:mm"),
                ClosedXML.Excel.XLDataType.TimeSpan => cell.GetTimeSpan().ToString(),
                _                                   => cell.GetString().Trim()
            };
        }
        catch
        {
            // Fallback: coba baca sebagai string biasa
            try { return cell.GetString().Trim(); }
            catch { return string.Empty; }
        }
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateSubModulePIC(int projectId, string subCode, string? picId)
    {
        var tasks = await _db.TestingTasks
            .Where(t => t.QEProjectId == projectId && t.SubModuleCode == subCode)
            .ToListAsync();

        foreach (var t in tasks)
        {
            t.PICId = string.IsNullOrEmpty(picId) ? null : picId;
        }
        await _db.SaveChangesAsync();

        string picName = "Belum diatur";
        if (!string.IsNullOrEmpty(picId))
        {
            var user = await _db.Users.FindAsync(picId);
            if (user != null) picName = user.FullName ?? user.UserName;
        }

        return Json(new { success = true, picName });
    }

    private async Task<string?> AutoResolvePICAsync(string fileName, string subModuleCode, int projectId)
    {
        // 1. Match from existing task with same SubModuleCode having a PIC
        var existingTask = await _db.TestingTasks
            .Where(t => t.SubModuleCode == subModuleCode && !string.IsNullOrEmpty(t.PICId))
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync();

        if (existingTask != null)
        {
            return existingTask.PICId;
        }

        // 2. Match from existing parent module
        string parentCode = subModuleCode.Split('.')[0];
        var existingParentTask = await _db.TestingTasks
            .Where(t => t.ParentModuleCode == parentCode && !string.IsNullOrEmpty(t.PICId))
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync();

        if (existingParentTask != null)
        {
            return existingParentTask.PICId;
        }

        // 3. Match user name/email from file path
        var activeUsers = await _db.Users.Where(u => u.IsActive).ToListAsync();
        foreach (var user in activeUsers)
        {
            if (!string.IsNullOrEmpty(user.FullName) && fileName.Contains(user.FullName, StringComparison.OrdinalIgnoreCase))
            {
                return user.Id;
            }

            var nameParts = (user.FullName ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in nameParts)
            {
                if (part.Length >= 3 && fileName.Contains(part, StringComparison.OrdinalIgnoreCase))
                {
                    return user.Id;
                }
            }

            if (!string.IsNullOrEmpty(user.Email) && fileName.Contains(user.Email.Split('@')[0], StringComparison.OrdinalIgnoreCase))
            {
                return user.Id;
            }
        }

        return null;
    }
}

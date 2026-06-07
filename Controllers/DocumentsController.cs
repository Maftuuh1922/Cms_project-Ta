using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;

namespace TestCaseMS.Controllers;

[Authorize]
public class DocumentsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;

    public DocumentsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
    {
        _db = db;
        _userManager = userManager;
        _env = env;
    }

    public async Task<IActionResult> Index(string? folder, string? search, string? sort)
    {
        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole("Admin");

        // Folder is null or empty means root
        string currentFolder = folder ?? "";

        IQueryable<Document> query = _db.Documents.Include(d => d.UploadedBy);

        if (!isAdmin)
            query = query.Where(d => d.IsPublic || d.UploadedById == userId);

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(d => d.Title.Contains(search) || d.OriginalFileName.Contains(search));
        }
        else
        {
            // Only show items in current folder if not searching
            query = query.Where(d => d.FolderName == currentFolder);
        }

        var itemsQuery = query;

        // Apply sorting
        if (sort == "nama_asc")
            itemsQuery = itemsQuery.OrderByDescending(d => d.Type == "Folder").ThenBy(d => d.Title);
        else if (sort == "nama_desc")
            itemsQuery = itemsQuery.OrderByDescending(d => d.Type == "Folder").ThenByDescending(d => d.Title);
        else if (sort == "tanggal_lama")
            itemsQuery = itemsQuery.OrderByDescending(d => d.Type == "Folder").ThenBy(d => d.CreatedAt);
        else
            itemsQuery = itemsQuery.OrderByDescending(d => d.Type == "Folder").ThenByDescending(d => d.CreatedAt);

        var items = await itemsQuery.ToListAsync();

        ViewBag.CurrentFolder = currentFolder;
        ViewBag.Search = search;
        ViewBag.Sort = sort;

        // Count files
        ViewBag.TotalFiles = await _db.Documents.CountAsync(d => d.Type != "Folder");

        // Populate users for sharing modal for Admin, Tester, and PIC
        ViewBag.Interns = await _db.Users.Where(u => u.Id != userId && u.IsActive).OrderBy(u => u.FullName).ToListAsync();

        return View(items);
    }

    [Authorize(Roles = "Admin,Tester,PIC")]
    public IActionResult Upload(string? folder)
    {
        ViewBag.CurrentFolder = folder ?? "";
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Tester,PIC")]
    [RequestSizeLimit(524288000)] // 500 MB to allow bulk folder upload
    [RequestFormLimits(MultipartBodyLengthLimit = 524288000)]
    public async Task<IActionResult> UploadAction(string? Title, string Type, string? LinkUrl, string? FolderName, string? Version, bool IsPublic, List<IFormFile>? files)
    {
        var userId = _userManager.GetUserId(User)!;
        FolderName = FolderName ?? "";
        string safeTitle = Title ?? "Untitled";

        if (Type == "Folder")
        {
            // Create a virtual folder
            var doc = new Document
            {
                Title = safeTitle,
                Type = "Folder",
                FolderName = FolderName,
                IsPublic = IsPublic,
                Version = "1.0",
                UploadedById = userId,
                CreatedAt = DateTime.UtcNow
            };
            _db.Documents.Add(doc);
            await _db.SaveChangesAsync();
            TempData["ToastMessage"] = $"Folder '{Title}' berhasil dibuat";
            return RedirectToAction(nameof(Index), new { folder = FolderName });
        }
        else if (Type == "Link")
        {
            var docTitle = string.IsNullOrEmpty(Title) ? (LinkUrl ?? "Tautan") : Title;
            var doc = new Document
            {
                Title = docTitle,
                Type = "Link",
                LinkUrl = LinkUrl,
                FolderName = FolderName,
                IsPublic = IsPublic,
                Version = Version ?? "1.0",
                UploadedById = userId,
                CreatedAt = DateTime.UtcNow
            };
            _db.Documents.Add(doc);
            await _db.SaveChangesAsync();
            TempData["ToastMessage"] = $"Tautan '{docTitle}' berhasil ditambahkan";
            return RedirectToAction(nameof(Index), new { folder = FolderName });
        }
        else if (Type == "File" || Type == "FolderUpload")
        {
            if (files == null || files.Count == 0)
            {
                TempData["Error"] = "Tidak ada file yang dipilih.";
                return RedirectToAction(nameof(Index), new { folder = FolderName });
            }

            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "documents");
            Directory.CreateDirectory(uploadsDir);

            foreach (var file in files)
            {
                if (file.Length > 0)
                {
                    var ext = Path.GetExtension(file.FileName);
                    var fileName = $"{Guid.NewGuid()}{ext}";
                    var filePath = Path.Combine(uploadsDir, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                        await file.CopyToAsync(stream);

                    var docTitle = safeTitle;
                    if (files.Count > 1 || string.IsNullOrEmpty(Title))
                    {
                        docTitle = file.FileName;
                    }

                    var doc = new Document
                    {
                        Title = docTitle,
                        Type = "File",
                        FilePath = $"/uploads/documents/{fileName}",
                        OriginalFileName = file.FileName,
                        FileSize = file.Length,
                        FolderName = FolderName,
                        IsPublic = IsPublic,
                        Version = Version ?? "1.0",
                        UploadedById = userId,
                        CreatedAt = DateTime.UtcNow
                    };
                    _db.Documents.Add(doc);
                }
            }
            await _db.SaveChangesAsync();
            TempData["ToastMessage"] = $"{files.Count} file berhasil diunggah";
            return RedirectToAction(nameof(Index), new { folder = FolderName });
        }

        return RedirectToAction(nameof(Index), new { folder = FolderName });
    }

    public async Task<IActionResult> Download(int id)
    {
        var doc = await _db.Documents.FindAsync(id);
        if (doc == null) return NotFound();

        if (doc.Type == "Link")
        {
            return Redirect(doc.LinkUrl ?? "#");
        }

        if (doc.Type != "File") return NotFound();

        var userId = _userManager.GetUserId(User)!;
        if (!User.IsInRole("Admin") && !doc.IsPublic) return Forbid();

        if (string.IsNullOrEmpty(doc.FilePath)) return NotFound();

        var fullPath = Path.Combine(_env.WebRootPath, doc.FilePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath)) return NotFound();

        var contentType = "application/octet-stream";
        return PhysicalFile(fullPath, contentType, doc.OriginalFileName);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Tester,PIC")]
    public async Task<IActionResult> Delete(int id)
    {
        var doc = await _db.Documents.FindAsync(id);
        if (doc != null)
        {
            var userId = _userManager.GetUserId(User)!;
            var isAdmin = User.IsInRole("Admin");
            if (!isAdmin && doc.UploadedById != userId)
            {
                return Forbid();
            }

            var parentFolder = doc.FolderName;

            if (doc.Type == "Folder")
            {
                var folderPath = string.IsNullOrEmpty(doc.FolderName) ? doc.Title : $"{doc.FolderName}/{doc.Title}";

                // Get all descendants
                var children = await _db.Documents
                    .Where(d => d.FolderName == folderPath || d.FolderName.StartsWith(folderPath + "/"))
                    .ToListAsync();

                foreach (var child in children)
                    if (!isAdmin && child.UploadedById != userId)
                    {
                        // Protect other users' files inside folder if somehow mixed (shouldn't happen under normal folder structures, but good safety net)
                        continue;
                    }

                foreach (var child in children)
                {
                    if (child.Type == "File" && !string.IsNullOrEmpty(child.FilePath))
                    {
                        var fp = Path.Combine(_env.WebRootPath, child.FilePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                        if (System.IO.File.Exists(fp)) System.IO.File.Delete(fp);
                    }
                }
                _db.Documents.RemoveRange(children);
            }

            if (doc.Type == "File" && !string.IsNullOrEmpty(doc.FilePath))
            {
                var fullPath = Path.Combine(_env.WebRootPath, doc.FilePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
            }

            _db.Documents.Remove(doc);
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index), new { folder = parentFolder });
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Tester,PIC")]
    public async Task<IActionResult> TogglePrivacy(int id)
    {
        var doc = await _db.Documents.FindAsync(id);
        if (doc != null)
        {
            var userId = _userManager.GetUserId(User)!;
            var isAdmin = User.IsInRole("Admin");
            if (!isAdmin && doc.UploadedById != userId)
            {
                return Forbid();
            }

            doc.IsPublic = !doc.IsPublic;
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index), new { folder = doc.FolderName });
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Tester,PIC")]
    public async Task<IActionResult> ShareAction(int id, string targetUserIds)
    {
        var doc = await _db.Documents.FindAsync(id);
        if (doc == null) return NotFound();

        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole("Admin");
        if (!isAdmin && doc.UploadedById != userId)
        {
            return Forbid();
        }

        if (!doc.IsPublic) {
            doc.IsPublic = true;
        }

        var userIdsToNotify = new List<string>();

        if (targetUserIds == "ALL")
        {
            var allUsers = await _db.Users.Where(u => u.Id != userId && u.IsActive).Select(u => u.Id).ToListAsync();
            userIdsToNotify.AddRange(allUsers);
        }
        else if (!string.IsNullOrEmpty(targetUserIds))
        {
            userIdsToNotify.AddRange(targetUserIds.Split(','));
        }

        var link = doc.Type == "Folder" ? $"/Documents?folder={Uri.EscapeDataString(string.IsNullOrEmpty(doc.FolderName) ? doc.Title : doc.FolderName + "/" + doc.Title)}"
                 : (doc.Type == "Link" ? doc.LinkUrl : $"/Documents/Download/{doc.Id}");

        var msg = $"Data dibagikan oleh {User.Identity?.Name}: {doc.Title}";

        foreach (var uid in userIdsToNotify.Distinct())
        {
            if (uid == userId) continue;
            _db.Notifications.Add(new Notification
            {
                UserId = uid,
                Message = msg,
                Link = link,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Berhasil dibagikan ke {userIdsToNotify.Count} pengguna.";
        return RedirectToAction(nameof(Index), new { folder = doc.FolderName });
    }
}

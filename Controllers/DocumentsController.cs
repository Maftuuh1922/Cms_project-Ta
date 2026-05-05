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

    public async Task<IActionResult> Index(string? category, string? search)
    {
        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole("Admin");

        IQueryable<Document> query = _db.Documents.Include(d => d.UploadedBy);

        if (!isAdmin)
            query = query.Where(d => d.IsPublic);

        if (!string.IsNullOrEmpty(category) && Enum.TryParse<DocumentCategory>(category, out var cat))
            query = query.Where(d => d.Category == cat);

        if (!string.IsNullOrEmpty(search))
            query = query.Where(d => d.Title.Contains(search));

        ViewBag.Category = category;
        ViewBag.Search = search;
        return View(await query.OrderByDescending(d => d.CreatedAt).ToListAsync());
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Upload() => View();

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    [RequestSizeLimit(104857600)] // 100 MB
    [RequestFormLimits(MultipartBodyLengthLimit = 104857600)]
    public async Task<IActionResult> Upload(Document model, IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            ModelState.AddModelError("file", "File harus dipilih.");
            return View(model);
        }

        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "documents");
        Directory.CreateDirectory(uploadsDir);

        var ext = Path.GetExtension(file.FileName);
        var fileName = $"{Guid.NewGuid()}{ext}";
        var filePath = Path.Combine(uploadsDir, fileName);

        using (var stream = new FileStream(filePath, FileMode.Create))
            await file.CopyToAsync(stream);

        model.FilePath = $"/uploads/documents/{fileName}";
        model.OriginalFileName = file.FileName;
        model.FileSize = file.Length;
        model.UploadedById = _userManager.GetUserId(User)!;
        model.CreatedAt = DateTime.UtcNow;
        if (string.IsNullOrEmpty(model.Version)) model.Version = "1.0";

        _db.Documents.Add(model);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Download(int id)
    {
        var doc = await _db.Documents.FindAsync(id);
        if (doc == null) return NotFound();

        var userId = _userManager.GetUserId(User)!;
        if (!User.IsInRole("Admin") && !doc.IsPublic) return Forbid();

        var fullPath = Path.Combine(_env.WebRootPath, doc.FilePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath)) return NotFound();

        var contentType = "application/octet-stream";
        return PhysicalFile(fullPath, contentType, doc.OriginalFileName);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var doc = await _db.Documents.FindAsync(id);
        if (doc != null)
        {
            var fullPath = Path.Combine(_env.WebRootPath, doc.FilePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
            _db.Documents.Remove(doc);
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}

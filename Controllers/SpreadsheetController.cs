using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;

namespace TestCaseMS.Controllers;

[Authorize]
public class SpreadsheetController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;

    public SpreadsheetController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
    {
        _context = context;
        _userManager = userManager;
        _env = env;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        var isPembimbing = User.IsInRole("Admin");

        var query = _context.SpreadsheetFiles
            .Include(s => s.UploadedBy)
            .Include(s => s.AssignedTo)
            .AsQueryable();

        if (!isPembimbing)
        {
            query = query.Where(s => s.AssignedToId == null || s.AssignedToId == user.Id);
        }

        var files = await query.OrderByDescending(s => s.UploadedAt).ToListAsync();
        
        ViewBag.IsPembimbing = isPembimbing;
        return View(files);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Upload()
    {
        var interns = await _userManager.GetUsersInRoleAsync("Intern");
        ViewBag.Interns = interns;
        return View();
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(IFormFile file, string? assignedToId, string? description, string? category)
    {
        if (file == null || file.Length == 0)
        {
            ModelState.AddModelError("", "Pilih file yang valid.");
            return await ReloadUploadView();
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowedExts = new[] { ".xlsx", ".csv", ".zip", ".rar", ".pdf", ".doc", ".docx" };
        if (!allowedExts.Contains(ext))
        {
            ModelState.AddModelError("", "Format file tidak didukung. Harap upload .xlsx, .csv, .zip, .rar, .pdf, atau .docx");
            return await ReloadUploadView();
        }

        if (file.Length > 100 * 1024 * 1024) // 100MB
        {
            ModelState.AddModelError("", "Ukuran file maksimal 100MB.");
            return await ReloadUploadView();
        }

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "spreadsheets");
        Directory.CreateDirectory(uploadsFolder);

        var uniqueFileName = Guid.NewGuid().ToString() + "_" + file.FileName;
        var filePath = Path.Combine(uploadsFolder, uniqueFileName);

        using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        var spreadsheet = new SpreadsheetFile
        {
            FileName = file.FileName,
            FilePath = "/uploads/spreadsheets/" + uniqueFileName,
            UploadedById = user.Id,
            AssignedToId = string.IsNullOrEmpty(assignedToId) ? null : assignedToId,
            Description = description,
            Category = string.IsNullOrWhiteSpace(category) ? "Umum" : category.Trim(),
            UploadedAt = DateTime.Now
        };

        _context.SpreadsheetFiles.Add(spreadsheet);
        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ReloadUploadView()
    {
        var interns = await _userManager.GetUsersInRoleAsync("Intern");
        ViewBag.Interns = interns;
        return View();
    }

    public async Task<IActionResult> Download(int id)
    {
        var file = await _context.SpreadsheetFiles.FindAsync(id);
        if (file == null) return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        if (!User.IsInRole("Admin") && file.AssignedToId != null && file.AssignedToId != user.Id)
        {
            return Forbid();
        }

        var filePath = Path.Combine(_env.WebRootPath, file.FilePath.TrimStart('/'));
        if (!System.IO.File.Exists(filePath))
            return NotFound();

        var memory = new MemoryStream();
        using (var stream = new FileStream(filePath, FileMode.Open))
        {
            await stream.CopyToAsync(memory);
        }
        memory.Position = 0;
        
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var contentType = ext switch
        {
            ".csv" => "text/csv",
            ".zip" => "application/zip",
            ".rar" => "application/x-rar-compressed",
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            _ => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
        };
        return File(memory, contentType, file.FileName);
    }
}

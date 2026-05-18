using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.Services;

namespace TestCaseMS.Controllers;

[Authorize]
public class TasksController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly NotificationService _notif;

    public TasksController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, NotificationService notif)
    {
        _db = db;
        _userManager = userManager;
        _notif = notif;
    }

    public async Task<IActionResult> Index(string? status, string? priority, string? search, string? category, string? sort)
    {
        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole("Admin");

        IQueryable<InternTask> query = _db.Tasks
            .Include(t => t.AssignedTo)
            .Include(t => t.CreatedBy);

        if (!isAdmin)
            query = query.Where(t => t.AssignedToId == userId);

        if (!string.IsNullOrEmpty(status) && Enum.TryParse<Models.TaskStatus>(status, out var s))
            query = query.Where(t => t.Status == s);

        if (!string.IsNullOrEmpty(priority) && Enum.TryParse<TaskPriority>(priority, out var p))
            query = query.Where(t => t.Priority == p);
            
        if (!string.IsNullOrEmpty(category))
            query = query.Where(t => t.Category == category);

        if (!string.IsNullOrEmpty(search))
            query = query.Where(t => t.Title.Contains(search) || (t.Description != null && t.Description.Contains(search)));

        ViewBag.Status = status;
        ViewBag.Priority = priority;
        ViewBag.Category = category;
        ViewBag.Search = search;
        ViewBag.Sort = sort;
        ViewBag.Interns = await _db.Users.Where(u => u.Role == "Intern" && u.IsActive).ToListAsync();

        if (sort == "nama_asc")
            query = query.OrderBy(t => t.Title);
        else if (sort == "nama_desc")
            query = query.OrderByDescending(t => t.Title);
        else if (sort == "tanggal_lama")
            query = query.OrderBy(t => t.CreatedAt);
        else
            query = query.OrderByDescending(t => t.CreatedAt);

        return View(await query.ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var task = await _db.Tasks
            .Include(t => t.AssignedTo)
            .Include(t => t.CreatedBy)
            .Include(t => t.Comments)
                .ThenInclude(c => c.User)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task == null) return NotFound();

        var userId = _userManager.GetUserId(User)!;
        if (!User.IsInRole("Admin") && task.AssignedToId != userId)
            return Forbid();

        return View(task);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create()
    {
        ViewBag.Interns = await _db.Users.Where(u => u.Role == "Intern" && u.IsActive).ToListAsync();
        ViewBag.Documents = await _db.Documents.OrderBy(d => d.FolderName).ThenBy(d => d.Title).ToListAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(InternTask model)
    {
        // Server-side fields — not from form
        model.CreatedById = _userManager.GetUserId(User)!;
        model.CreatedAt = DateTime.UtcNow;
        model.Status = Models.TaskStatus.Todo;          // always start as Todo
        
        string assignedToId = model.AssignedToId; // Simpan nilai asli

        ModelState.Remove(nameof(model.CreatedById));
        ModelState.Remove(nameof(model.AssignedToId));
        ModelState.Remove(nameof(model.Status));

        if (!ModelState.IsValid)
        {
            ViewBag.Interns = await _db.Users.Where(u => u.Role == "Intern" && u.IsActive).ToListAsync();
            ViewBag.Documents = await _db.Documents.OrderBy(d => d.FolderName).ThenBy(d => d.Title).ToListAsync();
            return View(model);
        }

        if (assignedToId == "ALL")
        {
            var interns = await _db.Users.Where(u => u.Role == "Intern" && u.IsActive).ToListAsync();
            var tasksToCreate = new List<InternTask>();
            foreach (var intern in interns)
            {
                var newTask = new InternTask
                {
                    Title = model.Title,
                    Description = model.Description,
                    Category = model.Category,
                    TechnicalInstructions = model.TechnicalInstructions,
                    Priority = model.Priority,
                    Deadline = model.Deadline,
                    EstimatedDuration = model.EstimatedDuration,
                    ReferenceLink = model.ReferenceLink,
                    GitHubUrl = model.GitHubUrl,
                    CreatedById = model.CreatedById,
                    CreatedAt = model.CreatedAt,
                    Status = model.Status,
                    AssignedToId = intern.Id
                };
                tasksToCreate.Add(newTask);
            }

            _db.Tasks.AddRange(tasksToCreate);
            await _db.SaveChangesAsync();

            foreach (var task in tasksToCreate)
            {
                await _notif.CreateAsync(
                    task.AssignedToId,
                    $"Kamu mendapat tugas baru: \"{task.Title}\" — Deadline: {task.Deadline:dd MMMM yyyy, HH:mm}",
                    $"/Tasks/Details/{task.Id}");
            }

            return RedirectToAction(nameof(Index));
        }
        else
        {
            if (string.IsNullOrEmpty(assignedToId)) model.AssignedToId = null;
            else model.AssignedToId = assignedToId;
            
            _db.Tasks.Add(model);
            await _db.SaveChangesAsync();

            if (model.AssignedToId != null)
                await _notif.CreateAsync(
                    model.AssignedToId,
                    $"Kamu mendapat tugas baru: \"{model.Title}\" — Deadline: {model.Deadline:dd MMMM yyyy, HH:mm}",
                    $"/Tasks/Details/{model.Id}");

            return RedirectToAction(nameof(Details), new { id = model.Id });
        }
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int id)
    {
        var task = await _db.Tasks.FindAsync(id);
        if (task == null) return NotFound();
        ViewBag.Interns = await _db.Users.Where(u => u.Role == "Intern" && u.IsActive).ToListAsync();
        ViewBag.Documents = await _db.Documents.OrderBy(d => d.FolderName).ThenBy(d => d.Title).ToListAsync();
        return View(task);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int id, InternTask model)
    {
        if (id != model.Id) return BadRequest();

        if (string.IsNullOrEmpty(model.AssignedToId)) model.AssignedToId = null;
        ModelState.Remove(nameof(model.CreatedById));
        ModelState.Remove(nameof(model.AssignedToId));

        if (!ModelState.IsValid)
        {
            ViewBag.Interns = await _db.Users.Where(u => u.Role == "Intern" && u.IsActive).ToListAsync();
            ViewBag.Documents = await _db.Documents.OrderBy(d => d.FolderName).ThenBy(d => d.Title).ToListAsync();
            return View(model);
        }

        var existing = await _db.Tasks.FindAsync(id);
        if (existing == null) return NotFound();

        existing.Title = model.Title;
        existing.Description = model.Description;
        existing.Priority = model.Priority;
        existing.Status = model.Status;
        existing.Deadline = model.Deadline;
        existing.AssignedToId = model.AssignedToId;
        existing.Category = model.Category;
        existing.TechnicalInstructions = model.TechnicalInstructions;
        existing.EstimatedDuration = model.EstimatedDuration;
        existing.ReferenceLink = model.ReferenceLink;
        existing.GitHubUrl = model.GitHubUrl;

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, Models.TaskStatus status)
    {
        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole("Admin");
        var task = await _db.Tasks.Include(t => t.AssignedTo).Include(t => t.CreatedBy).FirstOrDefaultAsync(t => t.Id == id);
        if (task == null) return NotFound();

        // Permission matrix
        if (!isAdmin && task.AssignedToId != userId) return Forbid();

        var allowed = false;
        if (isAdmin)
        {
            // Admin can: approve (NeedsReview→Done), reopen (any→Todo), start (Todo→OnProgress)
            allowed = status == Models.TaskStatus.Done && task.Status == Models.TaskStatus.NeedsReview
                   || status == Models.TaskStatus.Todo
                   || status == Models.TaskStatus.OnProgress && task.Status == Models.TaskStatus.Todo;
        }
        else
        {
            // Intern can: start (Todo→OnProgress), submit (OnProgress→NeedsReview), resubmit (Revision→NeedsReview)
            allowed = status == Models.TaskStatus.OnProgress && task.Status == Models.TaskStatus.Todo
                   || status == Models.TaskStatus.NeedsReview && (task.Status == Models.TaskStatus.OnProgress || task.Status == Models.TaskStatus.Revision);
        }

        if (!allowed) return Forbid();

        var prevStatus = task.Status;
        task.Status = status;
        if (status != Models.TaskStatus.Revision) task.RevisionNote = null;
        await _db.SaveChangesAsync();

        // Notifications
        var adminUsers = await _db.Users.Where(u => u.Role == "Admin" && u.IsActive).ToListAsync();
        if (status == Models.TaskStatus.NeedsReview && task.AssignedTo != null)
        {
            // Notify all admins
            foreach (var admin in adminUsers)
                await _notif.CreateAsync(admin.Id, $"📋 Task \"{task.Title}\" oleh {task.AssignedTo.FullName} siap direview.", $"/Tasks/Details/{task.Id}");
        }
        else if (status == Models.TaskStatus.Done && task.AssignedToId != null)
        {
            await _notif.CreateAsync(task.AssignedToId, $"✅ Task \"{task.Title}\" telah disetujui pembimbing!", $"/Tasks/Details/{task.Id}");
        }
        else if (status == Models.TaskStatus.OnProgress && prevStatus == Models.TaskStatus.Todo && task.AssignedToId != null)
        {
            foreach (var admin in adminUsers)
                await _notif.CreateAsync(admin.Id, $"🚀 {task.AssignedTo?.FullName} mulai mengerjakan \"{task.Title}\".", $"/Tasks/Details/{task.Id}");
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> RequestRevision(int id, string note)
    {
        var task = await _db.Tasks.Include(t => t.AssignedTo).FirstOrDefaultAsync(t => t.Id == id);
        if (task == null) return NotFound();
        if (task.Status != Models.TaskStatus.NeedsReview) return BadRequest();

        task.Status = Models.TaskStatus.Revision;
        task.RevisionNote = note;
        await _db.SaveChangesAsync();

        if (task.AssignedToId != null)
            await _notif.CreateAsync(task.AssignedToId,
                $"✏️ Task \"{task.Title}\" perlu direvisi: {note}",
                $"/Tasks/Details/{task.Id}");

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int taskId, string? content, IFormFile? file, string? linkUrl, string? linkTitle)
    {
        var userId = _userManager.GetUserId(User)!;
        var task = await _db.Tasks.FindAsync(taskId);
        if (task == null) return NotFound();
        if (!User.IsInRole("Admin") && task.AssignedToId != userId) return Forbid();

        // need at least one of: text, file, or link
        if (string.IsNullOrWhiteSpace(content) && file == null && string.IsNullOrWhiteSpace(linkUrl))
            return RedirectToAction(nameof(Details), new { id = taskId });

        var comment = new TaskComment
        {
            TaskId = taskId,
            UserId = userId,
            Content = content ?? string.Empty,
            CreatedAt = DateTime.UtcNow
        };

        if (file != null && file.Length > 0)
        {
            var dir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "tasks", taskId.ToString());
            Directory.CreateDirectory(dir);
            var safeFileName = $"{Guid.NewGuid()}_{Path.GetFileName(file.FileName)}";
            var filePath = Path.Combine(dir, safeFileName);
            await using var stream = new FileStream(filePath, FileMode.Create);
            await file.CopyToAsync(stream);
            comment.AttachmentPath = $"/uploads/tasks/{taskId}/{safeFileName}";
            comment.FileName = file.FileName;
        }

        if (!string.IsNullOrWhiteSpace(linkUrl))
        {
            comment.LinkUrl = linkUrl.Trim();
            comment.LinkTitle = string.IsNullOrWhiteSpace(linkTitle) ? linkUrl.Trim() : linkTitle.Trim();
        }

        _db.TaskComments.Add(comment);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id = taskId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> ExtendDeadline(int id, DateTime newDeadline, string? reason)
    {
        var task = await _db.Tasks.Include(t => t.AssignedTo).FirstOrDefaultAsync(t => t.Id == id);
        if (task == null) return NotFound();

        var oldDeadline = task.Deadline;
        task.Deadline = newDeadline;
        await _db.SaveChangesAsync();

        if (task.AssignedToId != null)
        {
            var msg = $"📅 Deadline tugas \"{task.Title}\" diperpanjang ke {newDeadline:dd MMM yyyy, HH:mm}";
            if (!string.IsNullOrWhiteSpace(reason))
                msg += $" — Alasan: {reason}";
            await _notif.CreateAsync(task.AssignedToId, msg, $"/Tasks/Details/{task.Id}");
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var task = await _db.Tasks.FindAsync(id);
        if (task != null)
        {
            _db.Tasks.Remove(task);
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}

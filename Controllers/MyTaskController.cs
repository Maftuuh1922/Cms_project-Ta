using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;

namespace TestCaseMS.Controllers;

[Authorize(Roles = "Intern")]
public class MyTaskController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public MyTaskController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        
        var tasks = await _db.TestingTasks
            .Include(t => t.Progress)
            .Where(t => t.AssignedToId == userId || t.AssignedToId == null)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
            
        return View(tasks);
    }

    public async Task<IActionResult> Detail(int id)
    {
        var userId = _userManager.GetUserId(User);
        
        var task = await _db.TestingTasks
            .Include(t => t.Progress)
            .FirstOrDefaultAsync(t => t.Id == id && (t.AssignedToId == userId || t.AssignedToId == null));

        if (task == null) return NotFound();
        return View(task);
    }
}

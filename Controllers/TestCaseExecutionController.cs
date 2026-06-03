using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TestCaseMS.Controllers
{
    [Authorize]
    public class TestCaseExecutionController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public TestCaseExecutionController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(int taskId)
        {
            var task = await _db.TestingTasks
                .Include(t => t.QEProject)
                .Include(t => t.TestCaseRows)
                .FirstOrDefaultAsync(t => t.Id == taskId);

            if (task == null) return NotFound();

            return View(task);
        }

        [HttpPost]
        public async Task<IActionResult> UpdateRowStatus([FromBody] UpdateStatusRequest req)
        {
            var row = await _db.TestCaseRows.FirstOrDefaultAsync(r => r.Id == req.RowId);
            if (row == null) return Json(new { success = false, message = "Row not found" });

            var user = await _userManager.GetUserAsync(User);
            
            row.Status = req.Status;
            row.ActualResult = req.ActualResult;
            row.TestedById = user?.Id;
            row.TestedAt = DateTime.Now;

            // Recalculate progress
            var task = await _db.TestingTasks
                .Include(t => t.TestCaseRows)
                .Include(t => t.Progress)
                .FirstOrDefaultAsync(t => t.Id == row.TestingTaskId);

            if (task != null)
            {
                if (task.Progress == null)
                {
                    task.Progress = new TestingProgress
                    {
                        TestingTaskId = task.Id,
                        SubModuleCode = task.SubModuleCode ?? "",
                        LastSyncAt = DateTime.Now
                    };
                    _db.TestingProgresses.Add(task.Progress);
                }

                int total = task.TestCaseRows.Count;
                int ok = task.TestCaseRows.Count(r => r.Status == "OK");
                int notOk = task.TestCaseRows.Count(r => r.Status == "NOT OK");
                int pending = task.TestCaseRows.Count(r => r.Status == "Pending");

                task.Progress.TotalTestCase = total;
                task.Progress.OkCount = ok;
                task.Progress.NotOkCount = notOk;
                task.Progress.BelumDitestCount = pending;
                task.Progress.ProgressPercent = total > 0 ? (int)Math.Round((double)ok / total * 100) : 0;
                task.Progress.LastSyncAt = DateTime.Now;
            }

            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }
    }

    public class UpdateStatusRequest
    {
        public int RowId { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? ActualResult { get; set; }
    }
}

using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;

namespace TestCaseMS.Services;

public class NotificationService
{
    private readonly ApplicationDbContext _db;

    public NotificationService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task SendDeadlineRemindersAsync()
    {
        var tomorrow = DateTime.Today.AddDays(1);

        var tasks = await _db.TestingTasks
            .Include(t => t.AssignedTo)
            .Include(t => t.Progress)
            .Where(t => t.Deadline.Date == tomorrow
                     && (t.Progress == null || t.Progress.ProgressPercent < 100)
                     && t.AssignedToId != null)
            .ToListAsync();

        foreach (var task in tasks)
        {
            var notification = new Notification
            {
                UserId = task.AssignedToId!,
                Message = $"Pengingat: Task \"{task.Title}\" jatuh tempo besok ({task.Deadline:dd MMM yyyy}).",
                Link = $"/TestingDashboard",
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            };
            _db.Notifications.Add(notification);
        }

        await _db.SaveChangesAsync();
    }

    public async Task CreateAsync(string userId, string message, string? link = null)
    {
        var notification = new Notification
        {
            UserId = userId,
            Message = message,
            Link = link,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };
        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync();
    }
}

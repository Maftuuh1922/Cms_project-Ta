using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TestCaseMS.Models;

namespace TestCaseMS.Controllers;

[Authorize]
public class ProfileController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;

    public ProfileController(UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
    {
        _userManager = userManager;
        _env = env;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        return View(user);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(string fullName, IFormFile? photo)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        user.FullName = fullName;

        if (photo != null && photo.Length > 0)
        {
            var dir = Path.Combine(_env.WebRootPath, "uploads", "photos");
            Directory.CreateDirectory(dir);
            var fileName = $"{user.Id}{Path.GetExtension(photo.FileName)}";
            var path = Path.Combine(dir, fileName);
            using var stream = new FileStream(path, FileMode.Create);
            await photo.CopyToAsync(stream);
            user.PhotoUrl = $"/uploads/photos/{fileName}";
        }

        await _userManager.UpdateAsync(user);
        TempData["Success"] = "Profil berhasil diperbarui.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();

        var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
            TempData["Error"] = string.Join(", ", result.Errors.Select(e => e.Description));
        else
            TempData["Success"] = "Password berhasil diubah.";

        return RedirectToAction(nameof(Index));
    }
}

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Models;
using TestCaseMS.Data;

namespace TestCaseMS.Services;

public static class SeedData
{
    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var context = serviceProvider.GetRequiredService<ApplicationDbContext>();

        // === ROLES ===
        string[] roles = ["Admin", "PIC", "Tester", "Intern"];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // === ADMIN ===
        const string adminEmail = "admin@primalogic.com";
        ApplicationUser? admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin == null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Administrator",
                Role = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                EmailConfirmed = true
            };
            var result = await userManager.CreateAsync(admin, "Admin123");
            if (result.Succeeded)
                await userManager.AddToRoleAsync(admin, "Admin");
        }

        // === INTERN USERS ===
        var internData = new[]
        {
            new { Email = "budi.santoso@gmail.com",    FullName = "Budi Santoso",    Password = "Intern123" },
            new { Email = "siti.rahayu@gmail.com",     FullName = "Siti Rahayu",     Password = "Intern123" },
            new { Email = "ahmad.fauzi@gmail.com",     FullName = "Ahmad Fauzi",     Password = "Intern123" },
            new { Email = "dewi.lestari@gmail.com",    FullName = "Dewi Lestari",    Password = "Intern123" },
            new { Email = "riko.pratama@gmail.com",    FullName = "Riko Pratama",    Password = "Intern123" },
        };

        var interns = new List<ApplicationUser>();
        foreach (var data in internData)
        {
            var user = await userManager.FindByEmailAsync(data.Email);
            if (user == null)
            {
                user = new ApplicationUser
                {
                    UserName = data.Email,
                    Email = data.Email,
                    FullName = data.FullName,
                    Role = "Intern",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddDays(-Random.Shared.Next(7, 30)),
                    EmailConfirmed = true
                };
                var result = await userManager.CreateAsync(user, data.Password);
                if (result.Succeeded)
                    await userManager.AddToRoleAsync(user, "Intern");
            }
            interns.Add(user);
        }

        // Skip seeding jika sudah ada data dokumen (sebagai penanda awal)
        if (await context.Documents.AnyAsync())
            return;

        // Reload admin
        admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin == null) return;

        var now = DateTime.UtcNow;



        // === DOCUMENTS ===
        var documents = new List<Document>
        {
            new()
            {
                Title = "SOP Pengerjaan Tugas Intern",
                Category = DocumentCategory.SOP,
                Version = "1.0",
                OriginalFileName = "SOP_Tugas_Intern.pdf",
                FilePath = "/uploads/docs/SOP_Tugas_Intern.pdf",
                FileSize = 245760, // 240 KB
                IsPublic = true,
                UploadedById = admin.Id,
                CreatedAt = now.AddDays(-25)
            },
            new()
            {
                Title = "Panduan Git & Version Control",
                Category = DocumentCategory.Panduan,
                Version = "2.1",
                OriginalFileName = "Panduan_Git.pdf",
                FilePath = "/uploads/docs/Panduan_Git.pdf",
                FileSize = 1048576, // 1 MB
                IsPublic = true,
                UploadedById = admin.Id,
                CreatedAt = now.AddDays(-20)
            },
            new()
            {
                Title = "Template Laporan Mingguan",
                Category = DocumentCategory.Template,
                Version = "1.0",
                OriginalFileName = "Template_Laporan.docx",
                FilePath = "/uploads/docs/Template_Laporan.docx",
                FileSize = 51200, // 50 KB
                IsPublic = true,
                UploadedById = admin.Id,
                CreatedAt = now.AddDays(-18)
            },
            new()
            {
                Title = "Coding Standard C# - Prima Logic",
                Category = DocumentCategory.SOP,
                Version = "1.2",
                OriginalFileName = "Coding_Standard_CSharp.pdf",
                FilePath = "/uploads/docs/Coding_Standard_CSharp.pdf",
                FileSize = 512000, // 500 KB
                IsPublic = true,
                UploadedById = admin.Id,
                CreatedAt = now.AddDays(-15)
            },
            new()
            {
                Title = "Panduan Deploy ke IIS Server",
                Category = DocumentCategory.Panduan,
                Version = "1.0",
                OriginalFileName = "Panduan_Deploy_IIS.pdf",
                FilePath = "/uploads/docs/Panduan_Deploy_IIS.pdf",
                FileSize = 819200, // 800 KB
                IsPublic = false,
                UploadedById = admin.Id,
                CreatedAt = now.AddDays(-10)
            },
        };

        context.Documents.AddRange(documents);

        // === ANNOUNCEMENTS ===
        var announcements = new List<Announcement>
        {
            new()
            {
                Title = "Selamat Datang di Program Magang Prima Logic!",
                Content = "Halo semuanya!\n\nSelamat datang di program magang Prima Logic batch Maret 2026. Beberapa hal penting:\n\n1. Jam kerja: Senin-Jumat, 08:00-17:00 WIB\n2. Gunakan InternHub untuk tracking tugas dan komunikasi\n3. Setiap Jumat wajib submit laporan mingguan\n4. Jika ada kendala, segera komunikasikan ke mentor\n\nSemangat dan selamat belajar!",
                Category = AnnouncementCategory.Penting,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-25)
            },
            new()
            {
                Title = "Maintenance Server - Sabtu, 8 Maret 2026",
                Content = "Informasi untuk seluruh intern:\n\nAkan dilakukan maintenance server pada:\nSabtu, 8 Maret 2026\nPukul 22:00 - 02:00 WIB\n\nSelama maintenance, akses ke InternHub dan GitLab akan terganggu. Pastikan sudah push semua pekerjaan sebelum waktu tersebut.\n\nTerima kasih atas pengertiannya.",
                Category = AnnouncementCategory.Info,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-5)
            },
            new()
            {
                Title = "Sharing Session: Best Practices Clean Code",
                Content = "Halo teman-teman!\n\nKami akan mengadakan sharing session:\n\nTopik: Best Practices Clean Code & SOLID Principles\nPembicara: Pak Andi (Senior Developer)\nRabu, 12 Maret 2026\n14:00 - 16:00 WIB\nRuang Meeting Lt. 3 / via Zoom\n\nWajib hadir untuk semua intern. Siapkan pertanyaan kalian!\n\nLink Zoom akan dikirim H-1.",
                Category = AnnouncementCategory.Reminder,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-3)
            },
            new()
            {
                Title = "Reminder: Submit Laporan Mingguan",
                Content = "Pengingat untuk seluruh intern:\n\nJangan lupa submit laporan mingguan setiap hari Jumat sebelum pukul 17:00 WIB.\n\nGunakan template yang sudah disediakan di halaman Dokumen.\n\nLaporan yang terlambat akan mempengaruhi penilaian akhir.",
                Category = AnnouncementCategory.Reminder,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-1)
            },
        };

        context.Announcements.AddRange(announcements);

        // === NOTIFICATIONS ===
        var notifications = new List<Notification>();



        // Notifikasi pengumuman untuk semua intern
        foreach (var announcement in announcements)
        {
            foreach (var intern in interns)
            {
                notifications.Add(new Notification
                {
                    UserId = intern.Id,
                    Message = $"Pengumuman baru: \"{announcement.Title}\"",
                    Link = "/Announcements",
                    IsRead = announcement.CreatedAt < now.AddDays(-3),
                    CreatedAt = announcement.CreatedAt
                });
            }
        }

        context.Notifications.AddRange(notifications);
        await context.SaveChangesAsync();
    }
}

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
        string[] roles = ["Admin", "Intern"];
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

        // Skip seeding jika sudah ada tugas
        if (await context.Tasks.AnyAsync())
            return;

        // Reload admin
        admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin == null) return;

        var now = DateTime.UtcNow;

        // === TASKS ===
        var tasks = new List<InternTask>
        {
            // --- Budi Santoso: 4 tugas ---
            new()
            {
                Title = "Buat halaman login dengan validasi",
                Description = "Implementasi halaman login menggunakan ASP.NET Identity. Pastikan ada validasi email format, password minimal 6 karakter, dan pesan error yang user-friendly.",
                TechnicalInstructions = "Gunakan Razor Pages, tambahkan anti-forgery token. Referensi: docs Microsoft Identity.",
                Category = "Development",
                Priority = TaskPriority.High,
                Status = Models.TaskStatus.Done,
                AssignedToId = interns[0].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-20),
                Deadline = now.AddDays(-10),
                EstimatedDuration = "3 Hari",
                ReferenceLink = "https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity"
            },
            new()
            {
                Title = "Implementasi CRUD data produk",
                Description = "Buat fitur Create, Read, Update, Delete untuk entitas Produk. Termasuk validasi input, upload gambar produk, dan pagination di halaman list.",
                TechnicalInstructions = "Gunakan Entity Framework Core, repository pattern. Upload gambar simpan di wwwroot/uploads.",
                Category = "Development",
                Priority = TaskPriority.High,
                Status = Models.TaskStatus.NeedsReview,
                AssignedToId = interns[0].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-10),
                Deadline = now.AddDays(-2),
                EstimatedDuration = "5 Hari",
                ReferenceLink = "https://gitlab.com/primalogic/product-crud"
            },
            new()
            {
                Title = "Buat unit test untuk modul autentikasi",
                Description = "Tulis unit test untuk login, register, logout, dan forgot password. Minimal coverage 80%.",
                TechnicalInstructions = "Gunakan xUnit + Moq. Mock UserManager dan SignInManager.",
                Category = "Testing",
                Priority = TaskPriority.Medium,
                Status = Models.TaskStatus.OnProgress,
                AssignedToId = interns[0].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-5),
                Deadline = now.AddDays(3),
                EstimatedDuration = "4 Hari"
            },
            new()
            {
                Title = "Dokumentasi API endpoint produk",
                Description = "Buat dokumentasi lengkap untuk semua API endpoint modul produk. Sertakan contoh request/response, status code, dan error handling.",
                Category = "Dokumentasi",
                Priority = TaskPriority.Low,
                Status = Models.TaskStatus.Todo,
                AssignedToId = interns[0].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-2),
                Deadline = now.AddDays(7),
                EstimatedDuration = "2 Hari"
            },

            // --- Siti Rahayu: 4 tugas ---
            new()
            {
                Title = "Desain database schema untuk modul inventory",
                Description = "Rancang ERD dan buat migration untuk modul inventory. Tabel: Products, Categories, Stocks, StockTransactions. Gunakan relasi yang tepat dan indexing.",
                TechnicalInstructions = "Gunakan EF Core Code First. Tambahkan seed data untuk kategori default.",
                Category = "Development",
                Priority = TaskPriority.High,
                Status = Models.TaskStatus.Done,
                AssignedToId = interns[1].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-18),
                Deadline = now.AddDays(-8),
                EstimatedDuration = "4 Hari"
            },
            new()
            {
                Title = "Buat halaman dashboard dengan chart",
                Description = "Implementasi dashboard yang menampilkan: total produk, stok rendah, grafik penjualan bulanan (bar chart), dan distribusi kategori (pie chart).",
                TechnicalInstructions = "Gunakan Chart.js untuk grafik. Data dari API endpoint.",
                Category = "Development",
                Priority = TaskPriority.Medium,
                Status = Models.TaskStatus.Done,
                AssignedToId = interns[1].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-12),
                Deadline = now.AddDays(-4),
                EstimatedDuration = "3 Hari"
            },
            new()
            {
                Title = "Implementasi fitur export laporan ke CSV",
                Description = "Buat fitur export data laporan penjualan dan stok ke format CSV. User bisa filter berdasarkan periode dan kategori sebelum export.",
                Category = "Development",
                Priority = TaskPriority.Medium,
                Status = Models.TaskStatus.OnProgress,
                AssignedToId = interns[1].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-4),
                Deadline = now.AddDays(4),
                EstimatedDuration = "3 Hari"
            },
            new()
            {
                Title = "Testing integrasi modul inventory",
                Description = "Lakukan integration testing untuk seluruh flow inventory: tambah produk -> update stok -> catat transaksi -> generate laporan. Buat test report.",
                Category = "Testing",
                Priority = TaskPriority.High,
                Status = Models.TaskStatus.Todo,
                AssignedToId = interns[1].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-1),
                Deadline = now.AddDays(6),
                EstimatedDuration = "3 Hari"
            },

            // --- Ahmad Fauzi: 4 tugas ---
            new()
            {
                Title = "Buat REST API untuk modul user management",
                Description = "Implementasi REST API: GET /users, GET /users/{id}, POST /users, PUT /users/{id}, DELETE /users/{id}. Tambahkan autentikasi JWT dan role-based authorization.",
                TechnicalInstructions = "Gunakan JWT Bearer token. Tambahkan Swagger dokumentasi.",
                Category = "Development",
                Priority = TaskPriority.High,
                Status = Models.TaskStatus.Revision,
                AssignedToId = interns[2].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-15),
                Deadline = now.AddDays(-3),
                EstimatedDuration = "5 Hari",
                ReferenceLink = "https://gitlab.com/primalogic/user-api"
            },
            new()
            {
                Title = "Optimasi query database yang lambat",
                Description = "Analisis dan optimasi query yang response time > 2 detik. Gunakan SQL Profiler untuk identifikasi bottleneck. Tambahkan index jika perlu.",
                TechnicalInstructions = "Cek query N+1, gunakan Include/ThenInclude yang tepat. Benchmark sebelum dan sesudah.",
                Category = "Development",
                Priority = TaskPriority.High,
                Status = Models.TaskStatus.OnProgress,
                AssignedToId = interns[2].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-6),
                Deadline = now.AddDays(1),
                EstimatedDuration = "4 Hari"
            },
            new()
            {
                Title = "Buat test case untuk fitur registrasi",
                Description = "Tulis test case lengkap (positif & negatif) untuk fitur registrasi user. Meliputi: validasi email, password strength, duplikat email, field kosong.",
                Category = "Testing",
                Priority = TaskPriority.Medium,
                Status = Models.TaskStatus.NeedsReview,
                AssignedToId = interns[2].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-8),
                Deadline = now.AddDays(-1),
                EstimatedDuration = "2 Hari"
            },
            new()
            {
                Title = "Tulis SOP deployment aplikasi",
                Description = "Buat SOP untuk proses deployment aplikasi ke server production. Termasuk: checklist pre-deploy, langkah deploy, rollback plan, dan post-deploy verification.",
                Category = "Dokumentasi",
                Priority = TaskPriority.Low,
                Status = Models.TaskStatus.Todo,
                AssignedToId = interns[2].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-2),
                Deadline = now.AddDays(10),
                EstimatedDuration = "3 Hari"
            },

            // --- Dewi Lestari: 3 tugas ---
            new()
            {
                Title = "Implementasi fitur notifikasi email",
                Description = "Buat sistem notifikasi via email untuk: tugas baru, deadline H-1, tugas selesai direview. Gunakan SMTP dengan template HTML yang rapi.",
                TechnicalInstructions = "Gunakan MailKit. Template email simpan di Views/EmailTemplates/.",
                Category = "Development",
                Priority = TaskPriority.Medium,
                Status = Models.TaskStatus.Done,
                AssignedToId = interns[3].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-14),
                Deadline = now.AddDays(-6),
                EstimatedDuration = "4 Hari"
            },
            new()
            {
                Title = "Buat fitur upload dan preview dokumen",
                Description = "Implementasi fitur upload dokumen (PDF, DOCX, gambar) dengan preview langsung di browser. Batasi ukuran file max 10MB. Tampilkan thumbnail untuk gambar.",
                Category = "Development",
                Priority = TaskPriority.Medium,
                Status = Models.TaskStatus.OnProgress,
                AssignedToId = interns[3].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-5),
                Deadline = now.AddDays(3),
                EstimatedDuration = "4 Hari"
            },
            new()
            {
                Title = "Regression testing setelah update framework",
                Description = "Lakukan regression testing menyeluruh setelah update .NET 9 ke .NET 10. Pastikan semua fitur existing tetap berjalan normal. Dokumentasikan hasil testing.",
                Category = "Testing",
                Priority = TaskPriority.High,
                Status = Models.TaskStatus.Todo,
                AssignedToId = interns[3].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-1),
                Deadline = now.AddDays(5),
                EstimatedDuration = "5 Hari"
            },

            // --- Riko Pratama: 3 tugas ---
            new()
            {
                Title = "Setup CI/CD pipeline dengan GitHub Actions",
                Description = "Konfigurasi GitHub Actions untuk: auto build, run unit test, dan deploy ke staging server. Buat workflow file .yml yang proper.",
                TechnicalInstructions = "Workflow: build -> test -> deploy ke IIS staging. Gunakan self-hosted runner.",
                Category = "Development",
                Priority = TaskPriority.High,
                Status = Models.TaskStatus.Done,
                AssignedToId = interns[4].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-16),
                Deadline = now.AddDays(-7),
                EstimatedDuration = "5 Hari",
                ReferenceLink = "https://github.com/primalogic/internhub/actions"
            },
            new()
            {
                Title = "Buat performance test dengan k6",
                Description = "Tulis script performance test menggunakan k6 untuk endpoint kritis: login, dashboard, list tugas. Target: 100 concurrent users, response time < 500ms.",
                TechnicalInstructions = "Install k6, buat script .js untuk setiap skenario. Output ke InfluxDB + Grafana.",
                Category = "Testing",
                Priority = TaskPriority.Medium,
                Status = Models.TaskStatus.OnProgress,
                AssignedToId = interns[4].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-7),
                Deadline = now.AddDays(2),
                EstimatedDuration = "4 Hari"
            },
            new()
            {
                Title = "Dokumentasi arsitektur sistem",
                Description = "Buat dokumentasi arsitektur sistem lengkap: system overview, component diagram, data flow, technology stack, dan deployment architecture.",
                Category = "Dokumentasi",
                Priority = TaskPriority.Low,
                Status = Models.TaskStatus.Todo,
                AssignedToId = interns[4].Id,
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-1),
                Deadline = now.AddDays(12),
                EstimatedDuration = "5 Hari"
            },
        };

        context.Tasks.AddRange(tasks);
        await context.SaveChangesAsync();

        // === COMMENTS pada beberapa tugas ===
        var reviewTask = tasks[1]; // CRUD produk - NeedsReview
        var revisiTask = tasks[8]; // REST API - Revision
        var selesaiTask = tasks[0]; // Login - Done

        var comments = new List<TaskComment>
        {
            // Komentar di tugas CRUD produk (Review)
            new()
            {
                TaskId = reviewTask.Id,
                UserId = interns[0].Id,
                Content = "Sudah selesai implementasi semua CRUD. Upload gambar juga sudah bisa. Mohon di-review.",
                CreatedAt = now.AddDays(-3)
            },
            new()
            {
                TaskId = reviewTask.Id,
                UserId = admin.Id,
                Content = "Saya cek dulu ya. Pastikan validasi file type untuk upload gambar sudah ada.",
                CreatedAt = now.AddDays(-2)
            },

            // Komentar di tugas REST API (Revisi)
            new()
            {
                TaskId = revisiTask.Id,
                UserId = interns[2].Id,
                Content = "API sudah jadi, JWT juga sudah diimplementasi. Mohon review.",
                CreatedAt = now.AddDays(-5)
            },
            new()
            {
                TaskId = revisiTask.Id,
                UserId = admin.Id,
                Content = "Beberapa catatan revisi:\n1. Endpoint DELETE harusnya soft delete, bukan hard delete\n2. Pagination belum ada di GET /users\n3. Error response format belum konsisten\n\nTolong diperbaiki ya.",
                CreatedAt = now.AddDays(-4)
            },
            new()
            {
                TaskId = revisiTask.Id,
                UserId = interns[2].Id,
                Content = "Baik, saya perbaiki sesuai catatan. Terima kasih feedbacknya.",
                CreatedAt = now.AddDays(-3)
            },

            // Komentar di tugas Login (Selesai)
            new()
            {
                TaskId = selesaiTask.Id,
                UserId = interns[0].Id,
                Content = "Halaman login sudah selesai. Validasi error message juga sudah ditambahkan.",
                CreatedAt = now.AddDays(-14)
            },
            new()
            {
                TaskId = selesaiTask.Id,
                UserId = admin.Id,
                Content = "Bagus! Sudah saya cek dan approved. Implementasinya rapi, good job!",
                CreatedAt = now.AddDays(-12)
            },
        };

        context.TaskComments.AddRange(comments);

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

        // Notifikasi untuk setiap intern yang dapat tugas
        foreach (var task in tasks)
        {
            notifications.Add(new Notification
            {
                UserId = task.AssignedToId!,
                Message = $"Tugas baru ditugaskan: \"{task.Title}\"",
                Link = $"/Tasks/Details/{task.Id}",
                IsRead = task.Status != Models.TaskStatus.Todo,
                CreatedAt = task.CreatedAt
            });
        }

        // Notifikasi review untuk admin
        foreach (var task in tasks.Where(t => t.Status == Models.TaskStatus.NeedsReview))
        {
            notifications.Add(new Notification
            {
                UserId = admin.Id,
                Message = $"Task \"{task.Title}\" oleh {interns.First(i => i.Id == task.AssignedToId).FullName} siap direview.",
                Link = $"/Tasks/Details/{task.Id}",
                IsRead = false,
                CreatedAt = now.AddDays(-2)
            });
        }

        // Notifikasi revisi untuk intern
        foreach (var task in tasks.Where(t => t.Status == Models.TaskStatus.Revision))
        {
            notifications.Add(new Notification
            {
                UserId = task.AssignedToId!,
                Message = $"Tugas \"{task.Title}\" perlu direvisi. Cek komentar admin.",
                Link = $"/Tasks/Details/{task.Id}",
                IsRead = false,
                CreatedAt = now.AddDays(-4)
            });
        }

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

using ClosedXML.Excel;
using System.Text;
using iText.IO.Font.Constants;
using iText.Kernel.Font;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using iText.Layout.Properties;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using ITextDocument = iText.Layout.Document;

namespace TestCaseMS.Services;

public class ReportService
{
    private readonly ApplicationDbContext _db;

    public ReportService(ApplicationDbContext db)
    {
        _db = db;
    }

    // ─── Task Reports ─────────────────────────────────────────────

    public async Task<byte[]> GenerateTaskExcelAsync()
    {
        var tasks = await _db.Tasks
            .Include(t => t.AssignedTo)
            .Include(t => t.CreatedBy)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Tasks");

        string[] headers = ["#", "Judul", "Priority", "Status", "Deadline", "Ditugaskan Ke", "Dibuat Oleh", "Tanggal Dibuat"];
        ApplyExcelHeader(sheet, headers);

        for (int i = 0; i < tasks.Count; i++)
        {
            var t = tasks[i];
            sheet.Cell(i + 2, 1).Value = i + 1;
            sheet.Cell(i + 2, 2).Value = t.Title;
            sheet.Cell(i + 2, 3).Value = t.Priority.ToString();
            sheet.Cell(i + 2, 4).Value = t.Status.ToString();
            sheet.Cell(i + 2, 5).Value = t.Deadline.ToString("dd/MM/yyyy");
            sheet.Cell(i + 2, 6).Value = t.AssignedTo?.FullName ?? "-";
            sheet.Cell(i + 2, 7).Value = t.CreatedBy?.FullName ?? "-";
            sheet.Cell(i + 2, 8).Value = t.CreatedAt.ToString("dd/MM/yyyy");
        }

        sheet.Columns().AdjustToContents();
        return ToBytes(workbook);
    }

    public async Task<byte[]> GenerateTaskPdfAsync()
    {
        var tasks = await _db.Tasks
            .Include(t => t.AssignedTo)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

        using var ms = new MemoryStream();
        var writer = new PdfWriter(ms);
        var pdf = new PdfDocument(writer);
        var doc = new ITextDocument(pdf);

        var boldFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
        var normalFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

        doc.Add(new Paragraph("Laporan Task - InternHub")
            .SetFontSize(18).SetFont(boldFont).SetMarginBottom(10));
        doc.Add(new Paragraph($"Dicetak: {DateTime.Now:dd MMMM yyyy HH:mm}")
            .SetFontSize(10).SetFont(normalFont).SetMarginBottom(20));

        var table = new Table(UnitValue.CreatePercentArray(new float[] { 5, 25, 15, 15, 20, 20 }))
            .UseAllAvailableWidth();

        foreach (var h in new[] { "#", "Judul", "Priority", "Status", "Deadline", "Ditugaskan Ke" })
            table.AddHeaderCell(new Cell().Add(new Paragraph(h).SetFont(boldFont)));

        for (int i = 0; i < tasks.Count; i++)
        {
            var t = tasks[i];
            table.AddCell(new Cell().Add(new Paragraph((i + 1).ToString()).SetFont(normalFont)));
            table.AddCell(new Cell().Add(new Paragraph(t.Title).SetFont(normalFont)));
            table.AddCell(new Cell().Add(new Paragraph(t.Priority.ToString()).SetFont(normalFont)));
            table.AddCell(new Cell().Add(new Paragraph(t.Status.ToString()).SetFont(normalFont)));
            table.AddCell(new Cell().Add(new Paragraph(t.Deadline.ToString("dd/MM/yyyy")).SetFont(normalFont)));
            table.AddCell(new Cell().Add(new Paragraph(t.AssignedTo?.FullName ?? "-").SetFont(normalFont)));
        }

        doc.Add(table);
        doc.Close();
        return ms.ToArray();
    }

    // ─── Intern Progress ──────────────────────────────────────────

    public async Task<byte[]> GenerateInternProgressExcelAsync()
    {
        var users = await _db.Users
            .Where(u => u.Role == "Intern" && u.IsActive)
            .ToListAsync();

        var allTasks = await _db.Tasks.ToListAsync();

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Progress Intern");

        string[] headers = ["#", "Nama Intern", "Email", "Todo", "On Progress", "Done", "Total", "% Selesai"];
        ApplyExcelHeader(sheet, headers);

        for (int i = 0; i < users.Count; i++)
        {
            var u = users[i];
            var userTasks = allTasks.Where(t => t.AssignedToId == u.Id).ToList();
            int todo = userTasks.Count(t => t.Status == Models.TaskStatus.Todo);
            int onProgress = userTasks.Count(t => t.Status == Models.TaskStatus.OnProgress);
            int done = userTasks.Count(t => t.Status == Models.TaskStatus.Done);
            int total = userTasks.Count;
            double pct = total > 0 ? Math.Round(done * 100.0 / total, 1) : 0;

            sheet.Cell(i + 2, 1).Value = i + 1;
            sheet.Cell(i + 2, 2).Value = u.FullName;
            sheet.Cell(i + 2, 3).Value = u.Email;
            sheet.Cell(i + 2, 4).Value = todo;
            sheet.Cell(i + 2, 5).Value = onProgress;
            sheet.Cell(i + 2, 6).Value = done;
            sheet.Cell(i + 2, 7).Value = total;
            sheet.Cell(i + 2, 8).Value = pct;
        }

        sheet.Columns().AdjustToContents();
        return ToBytes(workbook);
    }

    // ─── Document Reports ─────────────────────────────────────────

    public async Task<byte[]> GenerateDocumentExcelAsync()
    {
        var docs = await _db.Documents
            .Include(d => d.UploadedBy)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Dokumen");

        string[] headers = ["#", "Judul", "Kategori", "Versi", "Ukuran (KB)", "Publik", "Diunggah Oleh", "Tanggal Upload"];
        ApplyExcelHeader(sheet, headers);

        for (int i = 0; i < docs.Count; i++)
        {
            var d = docs[i];
            sheet.Cell(i + 2, 1).Value = i + 1;
            sheet.Cell(i + 2, 2).Value = d.Title;
            sheet.Cell(i + 2, 3).Value = d.Category.ToString();
            sheet.Cell(i + 2, 4).Value = d.Version;
            sheet.Cell(i + 2, 5).Value = Math.Round(d.FileSize / 1024.0, 1);
            sheet.Cell(i + 2, 6).Value = d.IsPublic ? "Ya" : "Tidak";
            sheet.Cell(i + 2, 7).Value = d.UploadedBy?.FullName ?? "-";
            sheet.Cell(i + 2, 8).Value = d.CreatedAt.ToString("dd/MM/yyyy");
        }

        sheet.Columns().AdjustToContents();
        return ToBytes(workbook);
    }

    // ─── Announcement Reports ─────────────────────────────────────

    public async Task<byte[]> GenerateAnnouncementExcelAsync()
    {
        var anns = await _db.Announcements
            .Include(a => a.CreatedBy)
            .Include(a => a.Reads)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Pengumuman");

        string[] headers = ["#", "Judul", "Kategori", "Status", "Jml Dibaca", "Dibuat Oleh", "Tanggal"];
        ApplyExcelHeader(sheet, headers);

        for (int i = 0; i < anns.Count; i++)
        {
            var a = anns[i];
            sheet.Cell(i + 2, 1).Value = i + 1;
            sheet.Cell(i + 2, 2).Value = a.Title;
            sheet.Cell(i + 2, 3).Value = a.Category.ToString();
            sheet.Cell(i + 2, 4).Value = a.IsArchived ? "Diarsipkan" : "Aktif";
            sheet.Cell(i + 2, 5).Value = a.Reads?.Count ?? 0;
            sheet.Cell(i + 2, 6).Value = a.CreatedBy?.FullName ?? "-";
            sheet.Cell(i + 2, 7).Value = a.CreatedAt.ToString("dd/MM/yyyy");
        }

        sheet.Columns().AdjustToContents();
        return ToBytes(workbook);
    }

    public async Task<byte[]> GenerateAnnouncementPdfAsync()
    {
        var anns = await _db.Announcements
            .Include(a => a.CreatedBy)
            .Include(a => a.Reads)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        using var ms = new MemoryStream();
        var writer = new PdfWriter(ms);
        var pdf = new PdfDocument(writer);
        var doc = new ITextDocument(pdf);

        var boldFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
        var normalFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

        doc.Add(new Paragraph("Laporan Pengumuman - InternHub")
            .SetFontSize(18).SetFont(boldFont).SetMarginBottom(10));
        doc.Add(new Paragraph($"Dicetak: {DateTime.Now:dd MMMM yyyy HH:mm}")
            .SetFontSize(10).SetFont(normalFont).SetMarginBottom(20));

        var table = new Table(UnitValue.CreatePercentArray(new float[] { 5, 30, 15, 15, 15, 20 }))
            .UseAllAvailableWidth();

        foreach (var h in new[] { "#", "Judul", "Kategori", "Status", "Dibaca", "Dibuat Oleh" })
            table.AddHeaderCell(new Cell().Add(new Paragraph(h).SetFont(boldFont)));

        for (int i = 0; i < anns.Count; i++)
        {
            var a = anns[i];
            table.AddCell(new Cell().Add(new Paragraph((i + 1).ToString()).SetFont(normalFont)));
            table.AddCell(new Cell().Add(new Paragraph(a.Title).SetFont(normalFont)));
            table.AddCell(new Cell().Add(new Paragraph(a.Category.ToString()).SetFont(normalFont)));
            table.AddCell(new Cell().Add(new Paragraph(a.IsArchived ? "Arsip" : "Aktif").SetFont(normalFont)));
            table.AddCell(new Cell().Add(new Paragraph((a.Reads?.Count ?? 0).ToString()).SetFont(normalFont)));
            table.AddCell(new Cell().Add(new Paragraph(a.CreatedBy?.FullName ?? "-").SetFont(normalFont)));
        }

        doc.Add(table);
        doc.Close();
        return ms.ToArray();
    }

    // ─── Intern Personal Progress ─────────────────────────────────

    public async Task<byte[]> GenerateMyProgressExcelAsync(string userId)
    {
        var tasks = await _db.Tasks
            .Where(t => t.AssignedToId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

        var user = await _db.Users.FindAsync(userId);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Progress Saya");

        // Title row
        sheet.Cell(1, 1).Value = $"Laporan Progress — {user?.FullName ?? "Intern"}";
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;
        sheet.Range(1, 1, 1, 7).Merge();

        sheet.Cell(2, 1).Value = $"Digenerate: {DateTime.Now:dd MMMM yyyy HH:mm}";
        sheet.Cell(2, 1).Style.Font.Italic = true;
        sheet.Range(2, 1, 2, 7).Merge();

        string[] headers = ["#", "Judul Tugas", "Kategori", "Prioritas", "Status", "Deadline", "Tanggal Dibuat"];
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = sheet.Cell(3, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1e40af");
            cell.Style.Font.FontColor = XLColor.White;
        }

        for (int i = 0; i < tasks.Count; i++)
        {
            var t = tasks[i];
            sheet.Cell(i + 4, 1).Value = i + 1;
            sheet.Cell(i + 4, 2).Value = t.Title;
            sheet.Cell(i + 4, 3).Value = t.Category ?? "-";
            sheet.Cell(i + 4, 4).Value = t.Priority.ToString();
            sheet.Cell(i + 4, 5).Value = t.Status.ToString();
            sheet.Cell(i + 4, 6).Value = t.Deadline.ToString("dd/MM/yyyy");
            sheet.Cell(i + 4, 7).Value = t.CreatedAt.ToString("dd/MM/yyyy");

            // Color-code status
            var statusCell = sheet.Cell(i + 4, 5);
            statusCell.Style.Fill.BackgroundColor = t.Status switch {
                TestCaseMS.Models.TaskStatus.Done        => XLColor.FromHtml("#dcfce7"),
                TestCaseMS.Models.TaskStatus.OnProgress  => XLColor.FromHtml("#dbeafe"),
                TestCaseMS.Models.TaskStatus.NeedsReview => XLColor.FromHtml("#f3e8ff"),
                TestCaseMS.Models.TaskStatus.Revision    => XLColor.FromHtml("#ffedd5"),
                _                                        => XLColor.FromHtml("#f1f5f9")
            };
        }

        sheet.Columns().AdjustToContents();
        return ToBytes(workbook);
    }

    // ─── CSV Reports ────────────────────────────────────────────

    public async Task<byte[]> GenerateTaskCsvAsync()
    {
        var tasks = await _db.Tasks
            .Include(t => t.AssignedTo)
            .Include(t => t.CreatedBy)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("No,Judul,Priority,Status,Deadline,Ditugaskan Ke,Dibuat Oleh,Tanggal Dibuat");
        for (int i = 0; i < tasks.Count; i++)
        {
            var t = tasks[i];
            sb.AppendLine($"{i + 1},{CsvEscape(t.Title)},{t.Priority},{t.Status},{t.Deadline:dd/MM/yyyy},{CsvEscape(t.AssignedTo?.FullName ?? "-")},{CsvEscape(t.CreatedBy?.FullName ?? "-")},{t.CreatedAt:dd/MM/yyyy}");
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    public async Task<byte[]> GenerateInternProgressCsvAsync()
    {
        var users = await _db.Users
            .Where(u => u.Role == "Intern" && u.IsActive)
            .ToListAsync();
        var allTasks = await _db.Tasks.ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("No,Nama Intern,Email,Todo,On Progress,Done,Total,% Selesai");
        for (int i = 0; i < users.Count; i++)
        {
            var u = users[i];
            var userTasks = allTasks.Where(t => t.AssignedToId == u.Id).ToList();
            int todo = userTasks.Count(t => t.Status == Models.TaskStatus.Todo);
            int onProgress = userTasks.Count(t => t.Status == Models.TaskStatus.OnProgress);
            int done = userTasks.Count(t => t.Status == Models.TaskStatus.Done);
            int total = userTasks.Count;
            double pct = total > 0 ? Math.Round(done * 100.0 / total, 1) : 0;
            sb.AppendLine($"{i + 1},{CsvEscape(u.FullName)},{CsvEscape(u.Email ?? "-")},{todo},{onProgress},{done},{total},{pct}");
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    public async Task<byte[]> GenerateDocumentCsvAsync()
    {
        var docs = await _db.Documents
            .Include(d => d.UploadedBy)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("No,Judul,Kategori,Versi,Ukuran (KB),Publik,Diunggah Oleh,Tanggal Upload");
        for (int i = 0; i < docs.Count; i++)
        {
            var d = docs[i];
            sb.AppendLine($"{i + 1},{CsvEscape(d.Title)},{d.Category},{d.Version},{Math.Round(d.FileSize / 1024.0, 1)},{(d.IsPublic ? "Ya" : "Tidak")},{CsvEscape(d.UploadedBy?.FullName ?? "-")},{d.CreatedAt:dd/MM/yyyy}");
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    public async Task<byte[]> GenerateAnnouncementCsvAsync()
    {
        var anns = await _db.Announcements
            .Include(a => a.CreatedBy)
            .Include(a => a.Reads)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("No,Judul,Kategori,Status,Jml Dibaca,Dibuat Oleh,Tanggal");
        for (int i = 0; i < anns.Count; i++)
        {
            var a = anns[i];
            sb.AppendLine($"{i + 1},{CsvEscape(a.Title)},{a.Category},{(a.IsArchived ? "Diarsipkan" : "Aktif")},{a.Reads?.Count ?? 0},{CsvEscape(a.CreatedBy?.FullName ?? "-")},{a.CreatedAt:dd/MM/yyyy}");
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    // ─── Helpers ──────────────────────────────────────────────────

    private static string CsvEscape(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }

    private static void ApplyExcelHeader(IXLWorksheet sheet, string[] headers)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = sheet.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1e40af");
            cell.Style.Font.FontColor = XLColor.White;
        }
    }

    private static byte[] ToBytes(XLWorkbook workbook)
    {
        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }
}

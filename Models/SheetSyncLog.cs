using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models
{
    /// <summary>
    /// Log setiap kali Apps Script mengirim data ke endpoint /api/sync-sheet.
    /// Berguna untuk audit, debugging, dan monitoring kesehatan integrasi.
    /// </summary>
    public class SheetSyncLog
    {
        [Key]
        public int Id { get; set; }

        /// <summary>Nama modul yang dikirim Apps Script (CONFIG.MODUL_NAME)</summary>
        [StringLength(200)]
        public string Modul { get; set; } = string.Empty;

        /// <summary>"single_update" atau "full_sync"</summary>
        [StringLength(30)]
        public string SyncType { get; set; } = string.Empty;

        /// <summary>Jumlah baris yang diproses dalam satu request</summary>
        public int RowsProcessed { get; set; }

        /// <summary>Jumlah baris yang baru ditambahkan (INSERT)</summary>
        public int RowsInserted { get; set; }

        /// <summary>Jumlah baris yang diperbarui (UPDATE)</summary>
        public int RowsUpdated { get; set; }

        /// <summary>Jumlah notifikasi NOT OK yang dikirim</summary>
        public int NotifSent { get; set; }

        public bool Success { get; set; } = true;
        public string? ErrorMessage { get; set; }

        public DateTime ReceivedAt { get; set; } = DateTime.Now;

        /// <summary>Waktu yang diklaim Apps Script saat pengiriman</summary>
        public DateTime? SheetSyncedAt { get; set; }
    }
}

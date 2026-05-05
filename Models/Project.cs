using System.ComponentModel.DataAnnotations;

namespace TestCaseMS.Models
{
    public class Project
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public string CreatedBy { get; set; } = string.Empty;

        // Relasi
        public ICollection<TestSuite>? TestSuites { get; set; }
    }
}
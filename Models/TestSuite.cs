using System.ComponentModel.DataAnnotations;

namespace TestCaseMS.Models
{
    public class TestSuite
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        // Relasi
        public ICollection<TestCase>? TestCases { get; set; }
    }
}
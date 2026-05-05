using System.ComponentModel.DataAnnotations;

namespace TestCaseMS.Models
{
    public class TestCase
    {
        public int Id { get; set; }

        [Required]
        public string Title { get; set; } = string.Empty;

        public string? Steps { get; set; }

        public string? ExpectedResult { get; set; }

        public string Priority { get; set; } = "Medium"; // Low, Medium, High

        public int TestSuiteId { get; set; }
        public TestSuite? TestSuite { get; set; }

        // Relasi
        public ICollection<TestExecution>? TestExecutions { get; set; }
    }
}
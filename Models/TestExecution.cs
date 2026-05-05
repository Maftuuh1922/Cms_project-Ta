using System.ComponentModel.DataAnnotations;

namespace TestCaseMS.Models
{
    public class TestExecution
    {
        public int Id { get; set; }

        public string Result { get; set; } = string.Empty; // Pass, Fail, Skip

        public string? Notes { get; set; }

        public DateTime ExecutedAt { get; set; } = DateTime.Now;

        public string ExecutedBy { get; set; } = string.Empty;

        public int TestCaseId { get; set; }
        public TestCase? TestCase { get; set; }
    }
}
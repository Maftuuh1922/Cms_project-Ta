using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TestCaseMS.Models
{
    public class TestCaseRow
    {
        [Key]
        public int Id { get; set; }

        public int TestingTaskId { get; set; }
        [ForeignKey("TestingTaskId")]
        public TestingTask? TestingTask { get; set; }

        public string RowNumber { get; set; } = string.Empty;

        [Required]
        public string Title { get; set; } = string.Empty; // Skenario / Test Case

        public string ExpectedResult { get; set; } = string.Empty;

        // "Pending", "OK", "NOT OK"
        public string Status { get; set; } = "Pending";

        public string? ActualResult { get; set; }

        public string? TestedById { get; set; }
        [ForeignKey("TestedById")]
        public ApplicationUser? TestedBy { get; set; }

        public DateTime? TestedAt { get; set; }
    }
}

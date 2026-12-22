
using System.ComponentModel.DataAnnotations;

namespace TaskManagementAPI.DTOs
{
    public class UpdateTaskDto
    {
        [Required]
        [StringLength(100, MinimumLength = 1)]
        public string Title { get; set; } = string.Empty;

        public bool IsCompleted { get; set; }

        public DateTime? DueDate { get; set; }

        [Required]
        [RegularExpression("^(Low|Medium|High)$",
            ErrorMessage = "Priority must be Low, Medium, or High.")]
        public string Priority { get; set; } = "Medium";

        [Range(1, int.MaxValue)]
        public int? Emp_Id { get; set; }

        [Range(1, int.MaxValue)]
        public int? AssignedToUserId { get; set; }
    }
}

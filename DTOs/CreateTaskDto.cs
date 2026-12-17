
using System.ComponentModel.DataAnnotations;

namespace TaskManagementAPI.DTOs
{
    public class CreateTaskDto
    {
        [Required]
        [StringLength(100)]
        public string Title { get; set; } = string.Empty;

        public DateTime? DueDate { get; set; }

        [Required]
        [RegularExpression("Low|Medium|High")]
        public string Priority { get; set; } = "Medium";

        public int? Emp_Id { get; set; }

        public int? AssignedToUserId { get; set; }
    }
}

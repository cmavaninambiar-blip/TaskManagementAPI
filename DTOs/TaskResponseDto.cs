
namespace TaskManagementAPI.DTOs
{
    public class TaskResponseDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public bool IsCompleted { get; set; }
        public DateTime? DueDate { get; set; }
        public string? Priority { get; set; }
        public int? Emp_Id { get; set; }
        public int? AssignedToUserId { get; set; }
    }
}

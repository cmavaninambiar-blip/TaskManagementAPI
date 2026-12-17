
namespace TaskManagementAPI.DTOs
{
    public class DatabaseTasksDto
    {
        public int TaskId { get; set; }
        public string Task_Name { get; set; } = string.Empty;
        public int? EmpId { get; set; }
        public int? Pro_Id { get; set; }
        public string? Status { get; set; }
        public string? AssignedTo { get; set; }
        public DateTime? DueDate { get; set; }
        public string? Priority { get; set; }
    }
}

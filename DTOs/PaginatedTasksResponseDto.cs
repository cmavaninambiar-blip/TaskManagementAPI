namespace TaskManagementAPI.DTOs
{
    public class PaginatedTasksResponseDto
    {
        public List<DatabaseTasksDto> Tasks { get; set; } = new();
        public int TotalRecords { get; set; }
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
    }
}

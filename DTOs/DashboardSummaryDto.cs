namespace TaskManagementAPI.DTOs
{
    public class DashboardSummaryDto
    {
        public int TotalTasks { get; set; }
        public int PendingTasks { get; set; }
        public int CompletedTasks { get; set; }
        public int OverdueTasks { get; set; }
        public int TotalEmployees { get; set; }
        public int TotalProjects { get; set; }
    }
}
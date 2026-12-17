using TaskManagementAPI.Models;
namespace TaskManagementAPI
{
    public class TaskService
    {
        private List<TaskItem> Tasks = new List<TaskItem>
        {
            new TaskItem{Id=1,Title="complete project",IsCompleted=false,DueDate=new DateTime(2026,12,5) },
            new TaskItem{Id=2,Title="Learn dotnet",IsCompleted=true,DueDate=new DateTime(2026,12,10) }
        };
        public List<TaskItem> GetTasks()
        {
                return Tasks;
        }
        
        public void AddTask(TaskItem task)
        {
            task.Id = Tasks.Count + 1;
            Tasks.Add(task);
        }
        public bool UpdateTask(int id, TaskItem updatedTask)
        {
            var task = Tasks.FirstOrDefault(t => t.Id == id);

            if (task == null)
            {
                return false;
            }

            task.Title = updatedTask.Title;
            task.IsCompleted = updatedTask.IsCompleted;
            task.DueDate = updatedTask.DueDate;

            return true;
        }
        public bool DeleteTask(int id)
        {
            var task = Tasks.FirstOrDefault(t => t.Id == id);
            if (task == null)
            {
                return false;
            }
            Tasks.Remove(task);
            return true;
        }
    }
}

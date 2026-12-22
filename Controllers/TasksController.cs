
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using System.Security.Claims;
using TaskManagementAPI.Models;
using TaskManagementAPI.DTOs;

namespace TaskManagementAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TasksController : ControllerBase
{
    private readonly SqlConnection _connection;

    public TasksController(SqlConnection connection)
    {
        _connection = connection;
    }

    private bool TryGetUserId(out int userId)
    {
        return int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out userId
        );
    }

    private bool EmployeeExists(int? employeeId)
    {
        if (!employeeId.HasValue)
            return true;

        using SqlCommand command = new SqlCommand(
            @"SELECT COUNT(1)
              FROM dbo.Employee
              WHERE Emp_Id = @EmpId
              AND IsDeleted = 0",
            _connection
        );

        command.Parameters.AddWithValue("@EmpId", employeeId.Value);

        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    private bool AssignedUserExists(int? assignedToUserId)
    {
        if (!assignedToUserId.HasValue)
            return true;

        using SqlCommand command = new SqlCommand(
            "SELECT COUNT(1) FROM dbo.Users WHERE UserId = @UserId",
            _connection
        );

        command.Parameters.AddWithValue("@UserId", assignedToUserId.Value);

        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    private bool TaskNameExists(string title)
    {
        using SqlCommand command = new SqlCommand(
            @"SELECT COUNT(1)
              FROM dbo.Tasks
              WHERE LOWER(LTRIM(RTRIM(Task_Name))) =
                    LOWER(LTRIM(RTRIM(@Title)))
              AND IsDeleted = 0",
            _connection
        );

        command.Parameters.AddWithValue("@Title", title.Trim());

        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    [HttpGet]
    public IActionResult Get()
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        List<TaskResponseDto> tasks = new();

        try
        {
            _connection.Open();

            string query = @"
            SELECT TaskId, Task_Name, Status, DueDate, Priority,
                   Emp_Id, AssignedToUserId
            FROM dbo.Tasks
            WHERE IsDeleted = 0
            AND (
                CreatedByUserId = @UserId
                OR AssignedToUserId = @UserId
            )";

            using SqlCommand command = new SqlCommand(query, _connection);
            command.Parameters.AddWithValue("@UserId", userId);

            using SqlDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                string status = reader.IsDBNull(2)
                    ? ""
                    : reader.GetString(2);

                tasks.Add(new TaskResponseDto
                {
                    Id = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    IsCompleted = status.Equals(
                        "Completed",
                        StringComparison.OrdinalIgnoreCase
                    ),
                    DueDate = reader.IsDBNull(3) ? null : reader.GetDateTime(3),
                    Priority = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Emp_Id = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                    AssignedToUserId = reader.IsDBNull(6) ? null : reader.GetInt32(6)
                });
            }

            return Ok(tasks);
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpPost]
    public IActionResult Post(CreateTaskDto taskDto)
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        try
        {
            _connection.Open();

            if (TaskNameExists(taskDto.Title))
                return Conflict("Task name already exists.");

            if (!EmployeeExists(taskDto.Emp_Id))
                return BadRequest("Selected employee does not exist.");

            if (!AssignedUserExists(taskDto.AssignedToUserId))
                return BadRequest("Assigned user does not exist.");

            if (taskDto.AssignedToUserId.HasValue &&
                taskDto.AssignedToUserId.Value != userId &&
                !User.IsInRole("Admin"))
            {
                return Forbid();
            }

            string query = @"
            INSERT INTO dbo.Tasks
                (Task_Name, Emp_Id, Status, DueDate, Priority,
                 CreatedByUserId, AssignedToUserId)
            OUTPUT INSERTED.TaskId
            VALUES
                (@Title, @EmpId, @Status, @DueDate, @Priority,
                 @UserId, @AssignedToUserId)";

            using SqlCommand command = new SqlCommand(query, _connection);

            command.Parameters.AddWithValue("@Title", taskDto.Title.Trim());
            command.Parameters.AddWithValue(
                "@EmpId",
                taskDto.Emp_Id.HasValue ? taskDto.Emp_Id.Value : DBNull.Value
            );
            command.Parameters.AddWithValue("@Status", "Pending");
            command.Parameters.AddWithValue(
                "@DueDate",
                taskDto.DueDate.HasValue ? taskDto.DueDate.Value : DBNull.Value
            );
            command.Parameters.AddWithValue("@Priority", taskDto.Priority);
            command.Parameters.AddWithValue("@UserId", userId);
            command.Parameters.AddWithValue(
                "@AssignedToUserId",
                taskDto.AssignedToUserId.HasValue
                    ? taskDto.AssignedToUserId.Value
                    : DBNull.Value
            );

            int newId = Convert.ToInt32(command.ExecuteScalar());

            return Ok(new TaskResponseDto
            {
                Id = newId,
                Title = taskDto.Title.Trim(),
                IsCompleted = false,
                DueDate = taskDto.DueDate,
                Priority = taskDto.Priority,
                Emp_Id = taskDto.Emp_Id
            });
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpPut("{id}")]
    public IActionResult Put(int id, UpdateTaskDto taskDto)
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        bool isAdmin = User.IsInRole("Admin");

        try
        {
            _connection.Open();

            if (!EmployeeExists(taskDto.Emp_Id))
                return BadRequest("Selected employee does not exist.");

            string query = isAdmin
                ? @"
                    UPDATE dbo.Tasks
                    SET Task_Name = @Title,
                        Status = @Status,
                        DueDate = @DueDate,
                        Priority = @Priority,
                        Emp_Id = @EmpId
                    WHERE TaskId = @Id
                    AND IsDeleted = 0"
                : @"
                    UPDATE dbo.Tasks
                    SET Task_Name = @Title,
                        Status = @Status,
                        DueDate = @DueDate,
                        Priority = @Priority,
                        Emp_Id = @EmpId
                    WHERE TaskId = @Id
                    AND IsDeleted = 0
                    AND (
                        CreatedByUserId = @UserId
                        OR AssignedToUserId = @UserId
                    )";

            using SqlCommand command = new SqlCommand(query, _connection);

            command.Parameters.AddWithValue("@Title", taskDto.Title);
            command.Parameters.AddWithValue(
                "@Status",
                taskDto.IsCompleted ? "Completed" : "Pending"
            );
            command.Parameters.AddWithValue(
                "@DueDate",
                taskDto.DueDate.HasValue ? taskDto.DueDate.Value : DBNull.Value
            );
            command.Parameters.AddWithValue("@Priority", taskDto.Priority);
            command.Parameters.AddWithValue(
                "@EmpId",
                taskDto.Emp_Id.HasValue ? taskDto.Emp_Id.Value : DBNull.Value
            );
            command.Parameters.AddWithValue("@Id", id);

            if (!isAdmin)
                command.Parameters.AddWithValue("@UserId", userId);

            int rows = command.ExecuteNonQuery();

            if (rows == 0)
                return NotFound("Task not found.");

            return Ok("Task updated successfully.");
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpDelete("{id}")]
    public IActionResult Delete(int id)
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        bool isAdmin = User.IsInRole("Admin");

        try
        {
            _connection.Open();

            string query = isAdmin
                ? @"
                    UPDATE dbo.Tasks
                    SET IsDeleted = 1
                    WHERE TaskId = @Id
                    AND IsDeleted = 0"
                : @"
                    UPDATE dbo.Tasks
                    SET IsDeleted = 1
                    WHERE TaskId = @Id
                    AND IsDeleted = 0
                    AND (
                        CreatedByUserId = @UserId
                        OR AssignedToUserId = @UserId
                    )";

            using SqlCommand command = new SqlCommand(query, _connection);

            command.Parameters.AddWithValue("@Id", id);

            if (!isAdmin)
                command.Parameters.AddWithValue("@UserId", userId);

            int rows = command.ExecuteNonQuery();

            if (rows == 0)
                return NotFound("Task not found.");

            return NoContent();
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpGet("database-tasks")]
    public IActionResult GetDatabaseTasks(
        string? status,
        string? sortBy,
        string? sortOrder,
        int pageNumber = 1,
        int pageSize = 5,
        string? search = null)
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        if (pageNumber < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("Invalid page number or page size.");

        string normalizedStatus = status?.Trim().ToLowerInvariant() ?? "";
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        string statusCondition = normalizedStatus switch
        {
            "" or "all" => "1 = 1",
            "pending" => "T.Status = 'Pending'",
            "completed" => "T.Status = 'Completed'",
            "overdue" => "T.DueDate < CAST(GETDATE() AS DATE) AND T.Status <> 'Completed'",
            _ => ""
        };

        if (statusCondition == "")
            return BadRequest("Invalid status filter.");

        string sortColumn = sortBy?.ToLower() switch
        {
            "task_name" => "T.Task_Name",
            "status" => "T.Status",
            "taskid" => "T.TaskId",
            _ => "T.TaskId"
        };

        string sortDirection =
            sortOrder?.ToUpper() == "DESC" ? "DESC" : "ASC";

        string searchCondition = @"
        (@Search IS NULL
        OR T.Task_Name LIKE @Search
        OR CAST(T.TaskId AS NVARCHAR(20)) LIKE @Search)";

        List<DatabaseTasksDto> tasks = new();

        try
        {
            _connection.Open();

            string countQuery = $@"
            SELECT COUNT(*)
            FROM dbo.Tasks T
            WHERE T.IsDeleted = 0
            AND (
                T.CreatedByUserId = @UserId
                OR T.AssignedToUserId = @UserId
            )
            AND ({statusCondition})
            AND {searchCondition}";

            int totalRecords;

            using (SqlCommand countCommand = new SqlCommand(countQuery, _connection))
            {
                countCommand.Parameters.AddWithValue("@UserId", userId);
                countCommand.Parameters.AddWithValue(
                    "@Search",
                    search == null ? DBNull.Value : $"%{search}%"
                );

                totalRecords = Convert.ToInt32(countCommand.ExecuteScalar());
            }

            string query = $@"
            SELECT T.Task_Name, T.TaskId, T.Emp_Id, T.Pro_Id,
                   T.Status, T.DueDate, T.Priority
            FROM dbo.Tasks T
            WHERE T.IsDeleted = 0
            AND (
                T.CreatedByUserId = @UserId
                OR T.AssignedToUserId = @UserId
            )
            AND ({statusCondition})
            AND {searchCondition}
            ORDER BY {sortColumn} {sortDirection}
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY";

            using (SqlCommand command = new SqlCommand(query, _connection))
            {
                command.Parameters.AddWithValue("@UserId", userId);
                command.Parameters.AddWithValue(
                    "@Search",
                    search == null ? DBNull.Value : $"%{search}%"
                );
                command.Parameters.AddWithValue(
                    "@Offset",
                    (pageNumber - 1) * pageSize
                );
                command.Parameters.AddWithValue("@PageSize", pageSize);

                using SqlDataReader reader = command.ExecuteReader();

                while (reader.Read())
                {
                    tasks.Add(new DatabaseTasksDto
                    {
                        Task_Name = reader.GetString(0),
                        TaskId = reader.GetInt32(1),
                        EmpId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                        Pro_Id = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                        Status = reader.IsDBNull(4) ? null : reader.GetString(4),
                        DueDate = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                        Priority = reader.IsDBNull(6) ? null : reader.GetString(6)
                    });
                }
            }

            return Ok(new PaginatedTasksResponseDto
            {
                Tasks = tasks,
                TotalRecords = totalRecords,
                PageNumber = pageNumber,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalRecords / pageSize)
            });
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpGet("admin/all-tasks")]
    [Authorize(Roles = "Admin")]
    public IActionResult GetAllTasks(
        string? status,
        int pageNumber = 1,
        int pageSize = 5,
        string? search = null)
    {
        string normalizedStatus = status?.Trim().ToLowerInvariant() ?? "";
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        string statusCondition = normalizedStatus switch
        {
            "" or "all" => "1 = 1",
            "pending" => "T.Status = 'Pending'",
            "completed" => "T.Status = 'Completed'",
            "overdue" => "T.DueDate < CAST(GETDATE() AS DATE) AND T.Status <> 'Completed'",
            _ => ""
        };

        if (statusCondition == "")
            return BadRequest("Invalid status filter.");

        if (pageNumber < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("Invalid page number or page size.");

        List<DatabaseTasksDto> tasks = new();

        try
        {
            _connection.Open();

            string searchCondition = @"
            (@Search IS NULL
            OR T.Task_Name LIKE @Search
            OR CAST(T.TaskId AS NVARCHAR(20)) LIKE @Search)";

            string countQuery = $@"
            SELECT COUNT(*)
            FROM dbo.Tasks T
            WHERE T.IsDeleted = 0
            AND ({statusCondition})
            AND {searchCondition}";

            int totalRecords;

            using (SqlCommand countCommand = new SqlCommand(countQuery, _connection))
            {
                countCommand.Parameters.AddWithValue(
                    "@Search",
                    search == null ? DBNull.Value : $"%{search}%"
                );

                totalRecords = Convert.ToInt32(countCommand.ExecuteScalar());
            }

            string query = $@"
            SELECT T.Task_Name, T.TaskId, T.Emp_Id, T.Pro_Id,
                   T.Status, U.FullName, T.DueDate, T.Priority
            FROM dbo.Tasks T
            LEFT JOIN dbo.Users U ON T.AssignedToUserId = U.UserId
            WHERE T.IsDeleted = 0
            AND ({statusCondition})
            AND {searchCondition}
            ORDER BY T.TaskId
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY";

            using (SqlCommand command = new SqlCommand(query, _connection))
            {
                command.Parameters.AddWithValue(
                    "@Search",
                    search == null ? DBNull.Value : $"%{search}%"
                );
                command.Parameters.AddWithValue(
                    "@Offset",
                    (pageNumber - 1) * pageSize
                );
                command.Parameters.AddWithValue("@PageSize", pageSize);

                using SqlDataReader reader = command.ExecuteReader();

                while (reader.Read())
                {
                    tasks.Add(new DatabaseTasksDto
                    {
                        Task_Name = reader.GetString(0),
                        TaskId = reader.GetInt32(1),
                        EmpId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                        Pro_Id = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                        Status = reader.IsDBNull(4) ? null : reader.GetString(4),
                        AssignedTo = reader.IsDBNull(5) ? null : reader.GetString(5),
                        DueDate = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                        Priority = reader.IsDBNull(7) ? null : reader.GetString(7)
                    });
                }
            }

            return Ok(new PaginatedTasksResponseDto
            {
                Tasks = tasks,
                TotalRecords = totalRecords,
                PageNumber = pageNumber,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalRecords / pageSize)
            });
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpGet("admin/dashboard-summary")]
    [Authorize(Roles = "Admin")]
    public IActionResult GetDashboardSummary()
    {
        try
        {
            _connection.Open();

            string query = @"
            SELECT
                (SELECT COUNT(*)
                 FROM dbo.Tasks
                 WHERE IsDeleted = 0) AS TotalTasks,

                (SELECT COUNT(*)
                 FROM dbo.Tasks
                 WHERE IsDeleted = 0
                 AND Status = 'Pending') AS PendingTasks,

                (SELECT COUNT(*)
                 FROM dbo.Tasks
                 WHERE IsDeleted = 0
                 AND Status = 'Completed') AS CompletedTasks,

                (SELECT COUNT(*)
                 FROM dbo.Tasks
                 WHERE IsDeleted = 0
                 AND DueDate < CAST(GETDATE() AS DATE)
                 AND Status <> 'Completed') AS OverdueTasks,

                (SELECT COUNT(*)
                 FROM dbo.Employee
                 WHERE IsDeleted = 0) AS TotalEmployees,

                (SELECT COUNT(*)
                 FROM dbo.Projects
                 WHERE IsDeleted=0) AS TotalProjects";

            using SqlCommand command = new SqlCommand(query, _connection);
            using SqlDataReader reader = command.ExecuteReader();

            if (reader.Read())
            {
                return Ok(new DashboardSummaryDto
                {
                    TotalTasks = reader.GetInt32(0),
                    PendingTasks = reader.GetInt32(1),
                    CompletedTasks = reader.GetInt32(2),
                    OverdueTasks = reader.GetInt32(3),
                    TotalEmployees = reader.GetInt32(4),
                    TotalProjects = reader.GetInt32(5)
                });
            }

            return Ok(new DashboardSummaryDto());
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpPost("database-tasks")]
    public IActionResult AddDatabaseTask(CreateTaskDto taskDto)
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        try
        {
            _connection.Open();

            if (TaskNameExists(taskDto.Title))
                return Conflict("Task name already exists.");

            if (!EmployeeExists(taskDto.Emp_Id))
                return BadRequest("Selected employee does not exist.");

            if (!AssignedUserExists(taskDto.AssignedToUserId))
                return BadRequest("Assigned user does not exist.");

            if (taskDto.AssignedToUserId.HasValue &&
                taskDto.AssignedToUserId.Value != userId &&
                !User.IsInRole("Admin"))
            {
                return Forbid();
            }

            string query = @"
            INSERT INTO dbo.Tasks
                (Task_Name, Emp_Id, Status, DueDate, Priority,
                 CreatedByUserId, AssignedToUserId)
            VALUES
                (@Title, @EmpId, @Status, @DueDate, @Priority,
                 @UserId, @AssignedToUserId)";

            using SqlCommand command = new SqlCommand(query, _connection);

            command.Parameters.AddWithValue("@Title", taskDto.Title.Trim());
            command.Parameters.AddWithValue(
                "@EmpId",
                taskDto.Emp_Id.HasValue ? taskDto.Emp_Id.Value : DBNull.Value
            );
            command.Parameters.AddWithValue("@Status", "Pending");
            command.Parameters.AddWithValue(
                "@DueDate",
                taskDto.DueDate.HasValue ? taskDto.DueDate.Value : DBNull.Value
            );
            command.Parameters.AddWithValue("@Priority", taskDto.Priority);
            command.Parameters.AddWithValue("@UserId", userId);
            command.Parameters.AddWithValue(
                "@AssignedToUserId",
                taskDto.AssignedToUserId.HasValue
                    ? taskDto.AssignedToUserId.Value
                    : DBNull.Value
            );

            command.ExecuteNonQuery();

            return Ok("Task saved successfully!");
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpPut("database-tasks/{id}")]
    public IActionResult UpdateDatabaseTask(int id, UpdateTaskDto taskDto)
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        bool isAdmin = User.IsInRole("Admin");

        try
        {
            _connection.Open();

            if (!EmployeeExists(taskDto.Emp_Id))
                return BadRequest("Selected employee does not exist.");

            if (isAdmin && !AssignedUserExists(taskDto.AssignedToUserId))
                return BadRequest("Assigned user does not exist.");

            string query = isAdmin
                ? @"
                UPDATE dbo.Tasks
                SET Task_Name = @Title,
                    Status = @Status,
                    DueDate = @DueDate,
                    Priority = @Priority,
                    Emp_Id = @EmpId,
                    AssignedToUserId = @AssignedToUserId
                WHERE TaskId = @TaskId
                AND IsDeleted = 0"
                : @"
                UPDATE dbo.Tasks
                SET Task_Name = @Title,
                    Status = @Status,
                    DueDate = @DueDate,
                    Priority = @Priority,
                    Emp_Id = @EmpId
                WHERE TaskId = @TaskId
                AND IsDeleted = 0
                AND (
                    CreatedByUserId = @UserId
                    OR AssignedToUserId = @UserId
                )";

            using SqlCommand command = new SqlCommand(query, _connection);

            command.Parameters.AddWithValue("@Title", taskDto.Title);
            command.Parameters.AddWithValue(
                "@Status",
                taskDto.IsCompleted ? "Completed" : "Pending"
            );
            command.Parameters.AddWithValue(
                "@DueDate",
                taskDto.DueDate.HasValue ? taskDto.DueDate.Value : DBNull.Value
            );
            command.Parameters.AddWithValue("@Priority", taskDto.Priority);
            command.Parameters.AddWithValue(
                "@EmpId",
                taskDto.Emp_Id.HasValue ? taskDto.Emp_Id.Value : DBNull.Value
            );
            command.Parameters.AddWithValue("@TaskId", id);

            if (isAdmin)
            {
                command.Parameters.AddWithValue(
                    "@AssignedToUserId",
                    taskDto.AssignedToUserId.HasValue
                        ? taskDto.AssignedToUserId.Value
                        : DBNull.Value
                );
            }
            else
            {
                command.Parameters.AddWithValue("@UserId", userId);
            }

            int rows = command.ExecuteNonQuery();

            if (rows == 0)
                return NotFound("Task not found.");

            return Ok("Task updated successfully.");
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpDelete("database-tasks/{id}")]
    public IActionResult DeleteDatabaseTask(int id)
    {
        if (!TryGetUserId(out int userId))
            return Unauthorized();

        bool isAdmin = User.IsInRole("Admin");

        try
        {
            _connection.Open();

            string query = isAdmin
                ? @"
                    UPDATE dbo.Tasks
                    SET IsDeleted = 1
                    WHERE TaskId = @TaskId
                    AND IsDeleted = 0"
                : @"
                    UPDATE dbo.Tasks
                    SET IsDeleted = 1
                    WHERE TaskId = @TaskId
                    AND IsDeleted = 0
                    AND (
                        CreatedByUserId = @UserId
                        OR AssignedToUserId = @UserId
                    )";

            using SqlCommand command = new SqlCommand(query, _connection);

            command.Parameters.AddWithValue("@TaskId", id);

            if (!isAdmin)
                command.Parameters.AddWithValue("@UserId", userId);

            int rows = command.ExecuteNonQuery();

            if (rows == 0)
                return NotFound("Task not found.");

            return Ok("Task deleted successfully!");
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpGet("deleted")]
    [Authorize(Roles = "Admin")]
    public IActionResult GetDeletedTasks(
        int pageNumber = 1,
        int pageSize = 5,
        string? search = null)
    {
        if (pageNumber < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("Invalid page number or page size.");

        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        List<DatabaseTasksDto> tasks = new();

        try
        {
            _connection.Open();

            string searchCondition = @"
            (@Search IS NULL
            OR T.Task_Name LIKE @Search
            OR CAST(T.TaskId AS NVARCHAR(20)) LIKE @Search)";

            string countQuery = $@"
            SELECT COUNT(*)
            FROM dbo.Tasks T
            WHERE T.IsDeleted = 1
            AND {searchCondition}";

            int totalRecords;

            using (SqlCommand countCommand = new SqlCommand(countQuery, _connection))
            {
                countCommand.Parameters.AddWithValue(
                    "@Search",
                    search == null ? DBNull.Value : $"%{search}%"
                );

                totalRecords = Convert.ToInt32(countCommand.ExecuteScalar());
            }

            string query = $@"
            SELECT T.Task_Name, T.TaskId, T.Emp_Id, T.Pro_Id,
                   T.Status, U.FullName, T.DueDate, T.Priority
            FROM dbo.Tasks T
            LEFT JOIN dbo.Users U ON T.AssignedToUserId = U.UserId
            WHERE T.IsDeleted = 1
            AND {searchCondition}
            ORDER BY T.TaskId DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY";

            using (SqlCommand command = new SqlCommand(query, _connection))
            {
                command.Parameters.AddWithValue(
                    "@Search",
                    search == null ? DBNull.Value : $"%{search}%"
                );
                command.Parameters.AddWithValue(
                    "@Offset",
                    (pageNumber - 1) * pageSize
                );
                command.Parameters.AddWithValue("@PageSize", pageSize);

                using SqlDataReader reader = command.ExecuteReader();

                while (reader.Read())
                {
                    tasks.Add(new DatabaseTasksDto
                    {
                        Task_Name = reader.GetString(0),
                        TaskId = reader.GetInt32(1),
                        EmpId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                        Pro_Id = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                        Status = reader.IsDBNull(4) ? null : reader.GetString(4),
                        AssignedTo = reader.IsDBNull(5) ? null : reader.GetString(5),
                        DueDate = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                        Priority = reader.IsDBNull(7) ? null : reader.GetString(7)
                    });
                }
            }

            return Ok(new PaginatedTasksResponseDto
            {
                Tasks = tasks,
                TotalRecords = totalRecords,
                PageNumber = pageNumber,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalRecords / pageSize)
            });
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpPut("{id}/restore")]
    [Authorize(Roles = "Admin")]
    public IActionResult RestoreTask(int id)
    {
        try
        {
            _connection.Open();

            string query = @"
            UPDATE dbo.Tasks
            SET IsDeleted = 0
            WHERE TaskId = @TaskId
            AND IsDeleted = 1";

            using SqlCommand command = new SqlCommand(query, _connection);
            command.Parameters.AddWithValue("@TaskId", id);

            int rows = command.ExecuteNonQuery();

            if (rows == 0)
                return NotFound("Deleted task not found.");

            return Ok("Task restored successfully!");
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }
}

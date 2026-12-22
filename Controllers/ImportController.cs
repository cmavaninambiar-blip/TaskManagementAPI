
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using System.Security.Claims;

namespace TaskManagementAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class ImportController : ControllerBase
{
    private readonly string _connectionString;

    public ImportController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    [HttpPost("employees")]
    public async Task<IActionResult> ImportEmployees(List<ImportEmployeeDto> employees)
    {
        if (employees == null || employees.Count == 0)
            return BadRequest("No employee records found.");

        int imported = 0;
        int skipped = 0;
        var errors = new List<string>();

        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        for (int i = 0; i < employees.Count; i++)
        {
            var employee = employees[i];
            string name = employee.Emp_Name?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add($"Row {i + 2}: Employee name is required.");
                continue;
            }

            if (employee.Age.HasValue &&
                (employee.Age.Value < 18 || employee.Age.Value > 100))
            {
                errors.Add($"Row {i + 2}: Age must be between 18 and 100.");
                continue;
            }

            try
            {
                using var check = new SqlCommand(
                    @"SELECT COUNT(1) FROM dbo.Employee
                      WHERE LOWER(LTRIM(RTRIM(Emp_Name))) = LOWER(@Name)
                      AND IsDeleted = 0", connection);

                check.Parameters.AddWithValue("@Name", name);

                if (Convert.ToInt32(await check.ExecuteScalarAsync()) > 0)
                {
                    skipped++;
                    continue;
                }

                using var command = new SqlCommand(
                    @"INSERT INTO dbo.Employee (Emp_Name, Age, Designation)
                      VALUES (@Name, @Age, @Designation)", connection);

                command.Parameters.AddWithValue("@Name", name);
                command.Parameters.AddWithValue(
                    "@Age", employee.Age.HasValue ? employee.Age.Value : DBNull.Value);
                command.Parameters.AddWithValue(
                    "@Designation",
                    (object?)employee.Designation?.Trim() ?? DBNull.Value);

                await command.ExecuteNonQueryAsync();
                imported++;
            }
            catch (SqlException)
            {
                errors.Add($"Row {i + 2}: Database error while importing employee.");
            }
        }

        return Ok(new { imported, skipped, failed = errors.Count, errors });
    }

    [HttpPost("projects")]
    public async Task<IActionResult> ImportProjects(List<ImportProjectDto> projects)
    {
        if (projects == null || projects.Count == 0)
            return BadRequest("No project records found.");

        int imported = 0;
        int skipped = 0;
        var errors = new List<string>();

        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        for (int i = 0; i < projects.Count; i++)
        {
            var project = projects[i];
            string name = project.Pro_Name?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add($"Row {i + 2}: Project name is required.");
                continue;
            }

            if (project.StartDate.HasValue && project.EndDate.HasValue &&
                project.EndDate.Value < project.StartDate.Value)
            {
                errors.Add($"Row {i + 2}: End date cannot be before start date.");
                continue;
            }

            try
            {
                using var check = new SqlCommand(
                    @"SELECT COUNT(1) FROM dbo.Projects
                      WHERE LOWER(LTRIM(RTRIM(Pro_Name))) = LOWER(@Name)
                      AND IsDeleted = 0", connection);

                check.Parameters.AddWithValue("@Name", name);

                if (Convert.ToInt32(await check.ExecuteScalarAsync()) > 0)
                {
                    skipped++;
                    continue;
                }

                using var command = new SqlCommand(
                    @"INSERT INTO dbo.Projects
                      (Pro_Name, StartDate, EndDate, IsDeleted)
                      VALUES (@Name, @StartDate, @EndDate, 0)", connection);

                command.Parameters.AddWithValue("@Name", name);
                command.Parameters.AddWithValue(
                    "@StartDate",
                    project.StartDate.HasValue ? project.StartDate.Value : DBNull.Value);
                command.Parameters.AddWithValue(
                    "@EndDate",
                    project.EndDate.HasValue ? project.EndDate.Value : DBNull.Value);

                await command.ExecuteNonQueryAsync();
                imported++;
            }
            catch (SqlException)
            {
                errors.Add($"Row {i + 2}: Database error while importing project.");
            }
        }

        return Ok(new { imported, skipped, failed = errors.Count, errors });
    }

    [HttpPost("tasks")]
    public async Task<IActionResult> ImportTasks(List<ImportTaskDto> tasks)
    {
        if (tasks == null || tasks.Count == 0)
            return BadRequest("No task records found.");

        if (!int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId))
            return Unauthorized();

        int imported = 0;
        int skipped = 0;
        var errors = new List<string>();

        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        for (int i = 0; i < tasks.Count; i++)
        {
            var task = tasks[i];
            string name = task.Task_Name?.Trim() ?? "";
            string status = string.IsNullOrWhiteSpace(task.Status)
                ? "Pending" : task.Status.Trim();
            string priority = string.IsNullOrWhiteSpace(task.Priority)
                ? "Medium" : task.Priority.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add($"Row {i + 2}: Task name is required.");
                continue;
            }

            if (name.Length > 100)
            {
                errors.Add($"Row {i + 2}: Task name cannot exceed 100 characters.");
                continue;
            }

            if (!status.Equals("Pending", StringComparison.OrdinalIgnoreCase) &&
                !status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Row {i + 2}: Status must be Pending or Completed.");
                continue;
            }

            if (!new[] { "Low", "Medium", "High" }.Contains(
                priority, StringComparer.OrdinalIgnoreCase))
            {
                errors.Add($"Row {i + 2}: Priority must be Low, Medium or High.");
                continue;
            }

            try
            {
                if (task.Emp_Id.HasValue)
                {
                    using var employeeCheck = new SqlCommand(
                        @"SELECT COUNT(1) FROM dbo.Employee
                          WHERE Emp_Id = @Id AND IsDeleted = 0", connection);

                    employeeCheck.Parameters.AddWithValue("@Id", task.Emp_Id.Value);

                    if (Convert.ToInt32(await employeeCheck.ExecuteScalarAsync()) == 0)
                    {
                        errors.Add($"Row {i + 2}: Employee ID does not exist or is deleted.");
                        continue;
                    }
                }

                if (task.Pro_Id.HasValue)
                {
                    using var projectCheck = new SqlCommand(
                        @"SELECT COUNT(1) FROM dbo.Projects
                          WHERE Pro_Id = @Id AND IsDeleted = 0", connection);

                    projectCheck.Parameters.AddWithValue("@Id", task.Pro_Id.Value);

                    if (Convert.ToInt32(await projectCheck.ExecuteScalarAsync()) == 0)
                    {
                        errors.Add($"Row {i + 2}: Project ID does not exist or is deleted.");
                        continue;
                    }
                }

                if (task.AssignedToUserId.HasValue)
                {
                    using var userCheck = new SqlCommand(
                        "SELECT COUNT(1) FROM dbo.Users WHERE UserId = @Id", connection);

                    userCheck.Parameters.AddWithValue("@Id", task.AssignedToUserId.Value);

                    if (Convert.ToInt32(await userCheck.ExecuteScalarAsync()) == 0)
                    {
                        errors.Add($"Row {i + 2}: Assigned User ID does not exist.");
                        continue;
                    }
                }

                using var duplicateCheck = new SqlCommand(
                    @"SELECT COUNT(1) FROM dbo.Tasks
                      WHERE LOWER(LTRIM(RTRIM(Task_Name))) = LOWER(@Name)
                      AND IsDeleted = 0", connection);

                duplicateCheck.Parameters.AddWithValue("@Name", name);

                if (Convert.ToInt32(await duplicateCheck.ExecuteScalarAsync()) > 0)
                {
                    skipped++;
                    continue;
                }

                using var command = new SqlCommand(
                    @"INSERT INTO dbo.Tasks
                      (Task_Name, Emp_Id, Pro_Id, Status, DueDate, Priority,
                       CreatedByUserId, AssignedToUserId, IsDeleted)
                      VALUES
                      (@Name, @EmpId, @ProId, @Status, @DueDate, @Priority,
                       @CreatedBy, @AssignedTo, 0)", connection);

                command.Parameters.AddWithValue("@Name", name);
                command.Parameters.AddWithValue(
                    "@EmpId", task.Emp_Id.HasValue ? task.Emp_Id.Value : DBNull.Value);
                command.Parameters.AddWithValue(
                    "@ProId", task.Pro_Id.HasValue ? task.Pro_Id.Value : DBNull.Value);
                command.Parameters.AddWithValue("@Status", status);
                command.Parameters.AddWithValue(
                    "@DueDate", task.DueDate.HasValue ? task.DueDate.Value : DBNull.Value);
                command.Parameters.AddWithValue("@Priority", priority);
                command.Parameters.AddWithValue("@CreatedBy", userId);
                command.Parameters.AddWithValue(
                    "@AssignedTo",
                    task.AssignedToUserId.HasValue
                        ? task.AssignedToUserId.Value : DBNull.Value);

                await command.ExecuteNonQueryAsync();
                imported++;
            }
            catch (SqlException)
            {
                errors.Add($"Row {i + 2}: Database error while importing task.");
            }
        }

        return Ok(new { imported, skipped, failed = errors.Count, errors });
    }
}

public class ImportEmployeeDto
{
    public string? Emp_Name { get; set; }
    public int? Age { get; set; }
    public string? Designation { get; set; }
}

public class ImportProjectDto
{
    public string? Pro_Name { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class ImportTaskDto
{
    public string? Task_Name { get; set; }
    public int? Emp_Id { get; set; }
    public int? Pro_Id { get; set; }
    public string? Status { get; set; }
    public DateTime? DueDate { get; set; }
    public string? Priority { get; set; }
    public int? AssignedToUserId { get; set; }
}

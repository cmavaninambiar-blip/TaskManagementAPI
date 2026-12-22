
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using TaskManagementAPI.DTOs;

namespace TaskManagementAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class ProjectsController : ControllerBase
    {
        private readonly string _connectionString;

        public ProjectsController(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        }

        [HttpGet]
        public async Task<IActionResult> GetProjects()
        {
            var projects = new List<ProjectResponseDto>();

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            var query = @"SELECT Pro_Id, Pro_Name, StartDate, EndDate
                          FROM Projects
                          WHERE IsDeleted = 0
                          ORDER BY Pro_Id DESC";

            using var command = new SqlCommand(query, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                projects.Add(new ProjectResponseDto
                {
                    Pro_Id = reader.GetInt32(0),
                    Pro_Name = reader.GetString(1),
                    StartDate = reader.IsDBNull(2) ? null : reader.GetDateTime(2),
                    EndDate = reader.IsDBNull(3) ? null : reader.GetDateTime(3)
                });
            }

            return Ok(projects);
        }

        [HttpPost]
        public async Task<IActionResult> CreateProject(CreateProjectDto project)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            var query = @"INSERT INTO Projects (Pro_Name, StartDate, EndDate, IsDeleted)
                          VALUES (@Pro_Name, @StartDate, @EndDate, 0)";

            using var command = new SqlCommand(query, connection);

            command.Parameters.AddWithValue("@Pro_Name", project.Pro_Name);
            command.Parameters.AddWithValue("@StartDate", (object?)project.StartDate ?? DBNull.Value);
            command.Parameters.AddWithValue("@EndDate", (object?)project.EndDate ?? DBNull.Value);

            await command.ExecuteNonQueryAsync();

            return Ok("Project created successfully");
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateProject(int id, CreateProjectDto project)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            var query = @"UPDATE Projects
                          SET Pro_Name = @Pro_Name,
                              StartDate = @StartDate,
                              EndDate = @EndDate
                          WHERE Pro_Id = @Id AND IsDeleted = 0";

            using var command = new SqlCommand(query, connection);

            command.Parameters.AddWithValue("@Id", id);
            command.Parameters.AddWithValue("@Pro_Name", project.Pro_Name);
            command.Parameters.AddWithValue("@StartDate", (object?)project.StartDate ?? DBNull.Value);
            command.Parameters.AddWithValue("@EndDate", (object?)project.EndDate ?? DBNull.Value);

            int rowsAffected = await command.ExecuteNonQueryAsync();

            if (rowsAffected == 0)
                return NotFound("Project not found");

            return Ok("Project updated successfully");
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProject(int id)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            var query = @"UPDATE Projects
                          SET IsDeleted = 1
                          WHERE Pro_Id = @Id AND IsDeleted = 0";

            using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Id", id);

            int rowsAffected = await command.ExecuteNonQueryAsync();

            if (rowsAffected == 0)
                return NotFound("Project not found");

            return Ok("Project moved to deleted projects successfully");
        }

        [HttpGet("deleted")]
        public async Task<IActionResult> GetDeletedProjects(
            int pageNumber = 1,
            int pageSize = 5,
            string? search = null)
        {
            if (pageNumber < 1)
                pageNumber = 1;

            if (pageSize < 1 || pageSize > 100)
                pageSize = 5;

            var projects = new List<ProjectResponseDto>();

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            var searchValue = $"%{search?.Trim() ?? ""}%";

            var countQuery = @"SELECT COUNT(*)
                               FROM Projects
                               WHERE IsDeleted = 1
                               AND (@Search = '%%'
                               OR CAST(Pro_Id AS NVARCHAR(20)) LIKE @Search
                               OR Pro_Name LIKE @Search)";

            using var countCommand = new SqlCommand(countQuery, connection);
            countCommand.Parameters.AddWithValue("@Search", searchValue);

            int totalRecords = Convert.ToInt32(
                await countCommand.ExecuteScalarAsync()
            );

            var query = @"SELECT Pro_Id, Pro_Name, StartDate, EndDate
                          FROM Projects
                          WHERE IsDeleted = 1
                          AND (@Search = '%%'
                          OR CAST(Pro_Id AS NVARCHAR(20)) LIKE @Search
                          OR Pro_Name LIKE @Search)
                          ORDER BY Pro_Id DESC
                          OFFSET @Offset ROWS
                          FETCH NEXT @PageSize ROWS ONLY";

            using var command = new SqlCommand(query, connection);

            command.Parameters.AddWithValue("@Search", searchValue);
            command.Parameters.AddWithValue("@Offset", (pageNumber - 1) * pageSize);
            command.Parameters.AddWithValue("@PageSize", pageSize);

            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                projects.Add(new ProjectResponseDto
                {
                    Pro_Id = reader.GetInt32(0),
                    Pro_Name = reader.GetString(1),
                    StartDate = reader.IsDBNull(2) ? null : reader.GetDateTime(2),
                    EndDate = reader.IsDBNull(3) ? null : reader.GetDateTime(3)
                });
            }

            int totalPages = (int)Math.Ceiling(totalRecords / (double)pageSize);

            return Ok(new
            {
                projects,
                totalRecords,
                pageNumber,
                pageSize,
                totalPages
            });
        }

        [HttpPut("{id}/restore")]
        public async Task<IActionResult> RestoreProject(int id)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            var query = @"UPDATE Projects
                          SET IsDeleted = 0
                          WHERE Pro_Id = @Id AND IsDeleted = 1";

            using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Id", id);

            int rowsAffected = await command.ExecuteNonQueryAsync();

            if (rowsAffected == 0)
                return NotFound("Deleted project not found");

            return Ok("Project restored successfully");
        }
    }
}

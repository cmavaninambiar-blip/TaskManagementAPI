using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using TaskManagementAPI.DTOs;

namespace TaskManagementAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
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

            var query = "SELECT Pro_Id, Pro_Name, StartDate, EndDate FROM Projects";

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

            var query = @"INSERT INTO Projects (Pro_Name, StartDate, EndDate)
                          VALUES (@Pro_Name, @StartDate, @EndDate)";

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
                          WHERE Pro_Id = @Id";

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

            var query = "DELETE FROM Projects WHERE Pro_Id = @Id";

            using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Id", id);

            int rowsAffected = await command.ExecuteNonQueryAsync();

            if (rowsAffected == 0)
                return NotFound("Project not found");

            return Ok("Project deleted successfully");
        }
    }
}

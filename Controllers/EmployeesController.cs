
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using TaskManagementAPI.DTOs;

namespace TaskManagementAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class EmployeesController : ControllerBase
{
    private readonly SqlConnection _connection;

    public EmployeesController(SqlConnection connection)
    {
        _connection = connection;
    }

    [HttpGet]
    public IActionResult GetEmployees()
    {
        List<EmployeeResponseDto> employees = new();

        try
        {
            _connection.Open();

            string query = @"
                SELECT Emp_Id, Emp_Name, Age, Designation
                FROM dbo.Employee
                WHERE IsDeleted = 0
                ORDER BY Emp_Id";

            using SqlCommand command = new(query, _connection);
            using SqlDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                employees.Add(new EmployeeResponseDto
                {
                    Emp_Id = reader.GetInt32(0),
                    Emp_Name = reader.GetString(1),
                    Age = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                    Designation = reader.IsDBNull(3) ? null : reader.GetString(3)
                });
            }

            return Ok(employees);
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpGet("deleted")]
    public IActionResult GetDeletedEmployees()
    {
        List<EmployeeResponseDto> employees = new();

        try
        {
            _connection.Open();

            string query = @"
                SELECT Emp_Id, Emp_Name, Age, Designation
                FROM dbo.Employee
                WHERE IsDeleted = 1
                ORDER BY Emp_Id";

            using SqlCommand command = new(query, _connection);
            using SqlDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                employees.Add(new EmployeeResponseDto
                {
                    Emp_Id = reader.GetInt32(0),
                    Emp_Name = reader.GetString(1),
                    Age = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                    Designation = reader.IsDBNull(3) ? null : reader.GetString(3)
                });
            }

            return Ok(employees);
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpPost]
    public IActionResult AddEmployee(CreateEmployeeDto dto)
    {
        try
        {
            _connection.Open();

            string query = @"
                INSERT INTO dbo.Employee (Emp_Name, Age, Designation)
                OUTPUT INSERTED.Emp_Id
                VALUES (@Name, @Age, @Designation)";

            using SqlCommand command = new(query, _connection);

            command.Parameters.AddWithValue("@Name", dto.Emp_Name);
            command.Parameters.AddWithValue(
                "@Age",
                dto.Age.HasValue ? dto.Age.Value : DBNull.Value);
            command.Parameters.AddWithValue(
                "@Designation",
                (object?)dto.Designation ?? DBNull.Value);

            int newId = Convert.ToInt32(command.ExecuteScalar());

            return Ok(new
            {
                message = "Employee added successfully",
                emp_Id = newId
            });
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }

    [HttpPut("{id}")]
    public IActionResult UpdateEmployee(int id, UpdateEmployeeDto dto)
    {
        try
        {
            _connection.Open();

            string query = @"
                UPDATE dbo.Employee
                SET Emp_Name = @Name,
                    Age = @Age,
                    Designation = @Designation
                WHERE Emp_Id = @Id AND IsDeleted = 0";

            using SqlCommand command = new(query, _connection);

            command.Parameters.AddWithValue("@Name", dto.Emp_Name);
            command.Parameters.AddWithValue(
                "@Age",
                dto.Age.HasValue ? dto.Age.Value : DBNull.Value);
            command.Parameters.AddWithValue(
                "@Designation",
                (object?)dto.Designation ?? DBNull.Value);
            command.Parameters.AddWithValue("@Id", id);

            int rows = command.ExecuteNonQuery();

            if (rows == 0)
                return NotFound("Active employee not found");

            return Ok("Employee updated successfully");
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }



    [HttpDelete("{id}")]
    public IActionResult DeleteEmployee(int id)
    {
        try
        {
            _connection.Open();

            string checkQuery = @"
            SELECT COUNT(*)
            FROM dbo.Tasks
            WHERE Emp_Id = @Id
            AND Status <> 'Completed'";

            using SqlCommand checkCommand = new(checkQuery, _connection);
            checkCommand.Parameters.AddWithValue("@Id", id);

            int activeTasks = Convert.ToInt32(checkCommand.ExecuteScalar());

            if (activeTasks > 0)
                return Conflict("Cannot delete employee because active tasks are assigned to them.");

            string query = @"
            UPDATE dbo.Employee
            SET IsDeleted = 1
            WHERE Emp_Id = @Id AND IsDeleted = 0";

            using SqlCommand command = new(query, _connection);
            command.Parameters.AddWithValue("@Id", id);

            int rows = command.ExecuteNonQuery();

            if (rows == 0)
                return NotFound("Active employee not found");

            return Ok("Employee moved to deleted employees successfully");
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }



    [HttpPut("{id}/restore")]
    public IActionResult RestoreEmployee(int id)
    {
        try
        {
            _connection.Open();

            string query = @"
                UPDATE dbo.Employee
                SET IsDeleted = 0
                WHERE Emp_Id = @Id AND IsDeleted = 1";

            using SqlCommand command = new(query, _connection);
            command.Parameters.AddWithValue("@Id", id);

            int rows = command.ExecuteNonQuery();

            if (rows == 0)
                return NotFound("Deleted employee not found");

            return Ok("Employee restored successfully");
        }
        finally
        {
            if (_connection.State == System.Data.ConnectionState.Open)
                _connection.Close();
        }
    }
}

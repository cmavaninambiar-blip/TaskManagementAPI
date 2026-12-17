
namespace TaskManagementAPI.DTOs;

public class EmployeeResponseDto
{
    public int Emp_Id { get; set; }
    public string Emp_Name { get; set; } = string.Empty;
    public int? Age { get; set; }
    public string? Designation { get; set; }
}

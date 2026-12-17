
using System.ComponentModel.DataAnnotations;

namespace TaskManagementAPI.DTOs;

public class CreateEmployeeDto
{
    [Required]
    [StringLength(50)]
    public string Emp_Name { get; set; } = string.Empty;

    public int? Age { get; set; }

    public string? Designation { get; set; }
}

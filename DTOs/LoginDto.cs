
using System.ComponentModel.DataAnnotations;

namespace TaskManagementAPI.DTOs
{
    public class LoginDto
    {
        [Required]
        [EmailAddress]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(128)]
        public string Password { get; set; } = string.Empty;
    }
}

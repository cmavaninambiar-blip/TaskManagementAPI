
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using System.Data;
using TaskManagementAPI.Models;
using TaskManagementAPI.DTOs;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace TaskManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly SqlConnection _connection;
        private readonly PasswordHasher<User> _passwordHasher = new();
        private readonly IConfiguration _configuration;

        public AuthController(
            SqlConnection connection,
            IConfiguration configuration)
        {
            _connection = connection;
            _configuration = configuration;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterDto dto)
        {
            await _connection.OpenAsync();

            try
            {
                string checkQuery =
                    "SELECT COUNT(*) FROM Users WHERE Email = @Email";

                using SqlCommand checkCommand =
                    new SqlCommand(checkQuery, _connection);

                checkCommand.Parameters.Add(
                    "@Email", SqlDbType.VarChar, 150).Value = dto.Email;

                int count = Convert.ToInt32(
                    await checkCommand.ExecuteScalarAsync());

                if (count > 0)
                {
                    return BadRequest("Email already registered.");
                }

                User user = new User
                {
                    FullName = dto.FullName,
                    Email = dto.Email
                };

                string passwordHash =
                    _passwordHasher.HashPassword(user, dto.Password);

                string insertQuery = @"
                    INSERT INTO Users (FullName, Email, PasswordHash)
                    VALUES (@FullName, @Email, @PasswordHash)";

                using SqlCommand insertCommand =
                    new SqlCommand(insertQuery, _connection);

                insertCommand.Parameters.Add(
                    "@FullName", SqlDbType.VarChar, 100).Value = dto.FullName;

                insertCommand.Parameters.Add(
                    "@Email", SqlDbType.VarChar, 150).Value = dto.Email;

                insertCommand.Parameters.Add(
                    "@PasswordHash", SqlDbType.VarChar, 255).Value = passwordHash;

                await insertCommand.ExecuteNonQueryAsync();

                return Ok("Registration successful!");
            }
            finally
            {
                await _connection.CloseAsync();
            }
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDto dto)
        {
            await _connection.OpenAsync();

            try
            {
                string query = @"
                    SELECT UserId, FullName, Email, PasswordHash, Role
                    FROM Users
                    WHERE Email = @Email";

                using SqlCommand command =
                    new SqlCommand(query, _connection);

                command.Parameters.Add(
                    "@Email", SqlDbType.VarChar, 150).Value = dto.Email;

                using SqlDataReader reader =
                    await command.ExecuteReaderAsync();

                if (!await reader.ReadAsync())
                {
                    return Unauthorized("Invalid email or password.");
                }

                User user = new User
                {
                    UserId = reader.GetInt32(0),
                    FullName = reader.GetString(1),
                    Email = reader.GetString(2),
                    PasswordHash = reader.GetString(3),
                    Role = reader.GetString(4)
                };

                var result = _passwordHasher.VerifyHashedPassword(
                    user,
                    user.PasswordHash,
                    dto.Password
                );

                if (result == PasswordVerificationResult.Failed)
                {
                    return Unauthorized("Invalid email or password.");
                }

                await reader.CloseAsync();

                var claims = new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                    new Claim(ClaimTypes.Name, user.FullName),
                    new Claim(ClaimTypes.Email, user.Email),
                    new Claim(ClaimTypes.Role, user.Role)
                };

                var key = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));

                var credentials = new SigningCredentials(
                    key,
                    SecurityAlgorithms.HmacSha256);

                var token = new JwtSecurityToken(
                    issuer: _configuration["Jwt:Issuer"],
                    audience: _configuration["Jwt:Audience"],
                    claims: claims,
                    expires: DateTime.UtcNow.AddHours(2),
                    signingCredentials: credentials
                );

                var jwtToken =
                    new JwtSecurityTokenHandler().WriteToken(token);

                return Ok(new
                {
                    message = "Login successful!",
                    token = jwtToken,
                    userId = user.UserId,
                    fullName = user.FullName,
                    email = user.Email,
                    role = user.Role
                });
            }
            finally
            {
                await _connection.CloseAsync();
            }
        }

        [HttpGet("users")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetUsers()
        {
            await _connection.OpenAsync();

            try
            {
                string query = @"
                    SELECT UserId, FullName, Email
                    FROM Users
                    ORDER BY FullName";

                using SqlCommand command =
                    new SqlCommand(query, _connection);

                using SqlDataReader reader =
                    await command.ExecuteReaderAsync();

                var users = new List<object>();

                while (await reader.ReadAsync())
                {
                    users.Add(new
                    {
                        userId = reader.GetInt32(0),
                        fullName = reader.GetString(1),
                        email = reader.GetString(2)
                    });
                }

                return Ok(users);
            }
            finally
            {
                await _connection.CloseAsync();
            }
        }
    }
}

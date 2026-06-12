using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using backend.Data;
using backend.DTOs;
using backend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;

    public AuthController(AppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == request.Email);
        if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return Unauthorized("Invalid email or password");

        var token = GenerateToken(user);
        return Ok(new LoginResponse(token, MapUser(user)));
    }

    [HttpPost("register")]
    public async Task<ActionResult<LoginResponse>> Register(RegisterRequest request)
    {
        if (await _db.Users.AnyAsync(u => u.Email == request.Email))
            return BadRequest("Email already registered");

        var user = new User
        {
            FullName = request.FullName,
            Email = request.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Department = request.Department,
            ManagerId = request.ManagerId,
            Role = UserRole.Employee
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        // Create default leave balances
        var leaveTypes = await _db.LeaveTypes.ToListAsync();
        foreach (var lt in leaveTypes)
        {
            _db.LeaveBalances.Add(new LeaveBalance
            {
                UserId = user.Id,
                LeaveTypeId = lt.Id,
                Year = DateTime.UtcNow.Year,
                TotalDays = lt.DefaultDays,
                UsedDays = 0
            });
        }
        await _db.SaveChangesAsync();

        var token = GenerateToken(user);
        return Ok(new LoginResponse(token, MapUser(user)));
    }

    [HttpPost("add-employee")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Manager")]
    public async Task<ActionResult<AddEmployeeResponse>> AddEmployee(ManagerAddEmployeeRequest request)
    {
        if (await _db.Users.AnyAsync(u => u.Email == request.Email))
            return BadRequest("Email already registered");

        var managerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var user = new User
        {
            FullName = request.FullName,
            Email = request.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Department = request.Department,
            ManagerId = managerId,
            Role = UserRole.Employee
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        // Create default leave balances
        var leaveTypes = await _db.LeaveTypes.ToListAsync();
        foreach (var lt in leaveTypes)
        {
            _db.LeaveBalances.Add(new LeaveBalance
            {
                UserId = user.Id,
                LeaveTypeId = lt.Id,
                Year = DateTime.UtcNow.Year,
                TotalDays = lt.DefaultDays,
                UsedDays = 0
            });
        }
        await _db.SaveChangesAsync();

        return Ok(new AddEmployeeResponse(MapUser(user), request.Email, request.Password));
    }

    private string GenerateToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, user.Role.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static UserDto MapUser(User u) =>
        new(u.Id, u.FullName, u.Email, u.Role.ToString(), u.Department, u.ManagerId);
}

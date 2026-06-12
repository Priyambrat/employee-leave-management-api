using System.ComponentModel.DataAnnotations;

namespace backend.Models;

public enum UserRole
{
    Employee,
    Manager
}

public class User
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Employee;

    public int? ManagerId { get; set; }
    public User? Manager { get; set; }

    [MaxLength(100)]
    public string Department { get; set; } = string.Empty;

    public ICollection<LeaveRequest> LeaveRequests { get; set; } = new List<LeaveRequest>();
    public ICollection<LeaveBalance> LeaveBalances { get; set; } = new List<LeaveBalance>();
}

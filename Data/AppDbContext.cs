using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using backend.Models;

namespace backend.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.ConfigureWarnings(w =>
            w.Ignore(RelationalEventId.PendingModelChangesWarning));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.HasOne(u => u.Manager)
                .WithMany()
                .HasForeignKey(u => u.ManagerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LeaveBalance>(e =>
        {
            e.HasIndex(lb => new { lb.UserId, lb.LeaveTypeId, lb.Year }).IsUnique();
        });

        // Seed leave types
        modelBuilder.Entity<LeaveType>().HasData(
            new LeaveType { Id = 1, Name = "Annual Leave", DefaultDays = 20 },
            new LeaveType { Id = 2, Name = "Sick Leave", DefaultDays = 10 },
            new LeaveType { Id = 3, Name = "Personal Leave", DefaultDays = 5 },
            new LeaveType { Id = 4, Name = "Maternity Leave", DefaultDays = 90 },
            new LeaveType { Id = 5, Name = "Paternity Leave", DefaultDays = 10 }
        );

        // Seed users (password: Password123)
        var passwordHash = BCrypt.Net.BCrypt.HashPassword("Password123");

        modelBuilder.Entity<User>().HasData(
            new User { Id = 1, FullName = "Admin Manager", Email = "manager@company.com", PasswordHash = passwordHash, Role = UserRole.Manager, Department = "Management" },
            new User { Id = 2, FullName = "John Employee", Email = "john@company.com", PasswordHash = passwordHash, Role = UserRole.Employee, ManagerId = 1, Department = "Engineering" },
            new User { Id = 3, FullName = "Jane Employee", Email = "jane@company.com", PasswordHash = passwordHash, Role = UserRole.Employee, ManagerId = 1, Department = "Engineering" },
            new User { Id = 4, FullName = "Bob Employee", Email = "bob@company.com", PasswordHash = passwordHash, Role = UserRole.Employee, ManagerId = 1, Department = "Design" }
        );

        // Seed leave balances for current year
        var year = DateTime.UtcNow.Year;
        int balanceId = 1;
        for (int userId = 1; userId <= 4; userId++)
        {
            for (int leaveTypeId = 1; leaveTypeId <= 5; leaveTypeId++)
            {
                var defaultDays = leaveTypeId switch { 1 => 20, 2 => 10, 3 => 5, 4 => 90, 5 => 10, _ => 0 };
                modelBuilder.Entity<LeaveBalance>().HasData(
                    new LeaveBalance { Id = balanceId++, UserId = userId, LeaveTypeId = leaveTypeId, Year = year, TotalDays = defaultDays, UsedDays = 0 }
                );
            }
        }
    }
}

using System.Security.Claims;
using backend.Data;
using backend.DTOs;
using backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LeaveController : ControllerBase
{
    private readonly AppDbContext _db;

    public LeaveController(AppDbContext db) => _db = db;

    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string CurrentUserRole => User.FindFirstValue(ClaimTypes.Role)!;

    [HttpGet("types")]
    public async Task<ActionResult<List<LeaveTypeDto>>> GetLeaveTypes()
    {
        var types = await _db.LeaveTypes.Select(t => new LeaveTypeDto(t.Id, t.Name, t.DefaultDays)).ToListAsync();
        return Ok(types);
    }

    [HttpGet("balance")]
    public async Task<ActionResult<List<LeaveBalanceDto>>> GetMyBalance()
    {
        var year = DateTime.UtcNow.Year;
        var balances = await _db.LeaveBalances
            .Include(b => b.LeaveType)
            .Where(b => b.UserId == UserId && b.Year == year)
            .Select(b => new LeaveBalanceDto(b.LeaveTypeId, b.LeaveType.Name, b.TotalDays, b.UsedDays, b.TotalDays - b.UsedDays))
            .ToListAsync();
        return Ok(balances);
    }

    [HttpPost("apply")]
    public async Task<ActionResult<LeaveRequestDto>> ApplyLeave(CreateLeaveRequest request)
    {
        var totalDays = (int)(request.EndDate.Date - request.StartDate.Date).TotalDays + 1;
        if (totalDays <= 0)
            return BadRequest("End date must be after start date");

        var year = request.StartDate.Year;
        var balance = await _db.LeaveBalances
            .FirstOrDefaultAsync(b => b.UserId == UserId && b.LeaveTypeId == request.LeaveTypeId && b.Year == year);

        if (balance == null)
            return BadRequest("No leave balance found for this leave type");

        if (balance.RemainingDays < totalDays)
            return BadRequest($"Insufficient leave balance. Available: {balance.RemainingDays} days");

        var leave = new LeaveRequest
        {
            UserId = UserId,
            LeaveTypeId = request.LeaveTypeId,
            StartDate = request.StartDate.Date,
            EndDate = request.EndDate.Date,
            TotalDays = totalDays,
            Reason = request.Reason,
            Status = LeaveStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _db.LeaveRequests.Add(leave);
        await _db.SaveChangesAsync();

        return Ok(await MapLeaveRequest(leave.Id));
    }

    [HttpGet("my-requests")]
    public async Task<ActionResult<List<LeaveRequestDto>>> GetMyRequests()
    {
        var requests = await _db.LeaveRequests
            .Include(r => r.User)
            .Include(r => r.LeaveType)
            .Where(r => r.UserId == UserId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new LeaveRequestDto(
                r.Id, r.UserId, r.User.FullName, r.User.Department,
                r.LeaveTypeId, r.LeaveType.Name,
                r.StartDate, r.EndDate, r.TotalDays,
                r.Reason, r.Status.ToString(), r.ManagerComment,
                r.CreatedAt, r.ReviewedAt))
            .ToListAsync();
        return Ok(requests);
    }

    [HttpGet("pending")]
    [Authorize(Roles = "Manager")]
    public async Task<ActionResult<List<LeaveRequestDto>>> GetPendingRequests()
    {
        var requests = await _db.LeaveRequests
            .Include(r => r.User)
            .Include(r => r.LeaveType)
            .Where(r => r.User.ManagerId == UserId && r.Status == LeaveStatus.Pending)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new LeaveRequestDto(
                r.Id, r.UserId, r.User.FullName, r.User.Department,
                r.LeaveTypeId, r.LeaveType.Name,
                r.StartDate, r.EndDate, r.TotalDays,
                r.Reason, r.Status.ToString(), r.ManagerComment,
                r.CreatedAt, r.ReviewedAt))
            .ToListAsync();
        return Ok(requests);
    }

    [HttpGet("team-requests")]
    [Authorize(Roles = "Manager")]
    public async Task<ActionResult<List<LeaveRequestDto>>> GetTeamRequests()
    {
        var requests = await _db.LeaveRequests
            .Include(r => r.User)
            .Include(r => r.LeaveType)
            .Where(r => r.User.ManagerId == UserId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new LeaveRequestDto(
                r.Id, r.UserId, r.User.FullName, r.User.Department,
                r.LeaveTypeId, r.LeaveType.Name,
                r.StartDate, r.EndDate, r.TotalDays,
                r.Reason, r.Status.ToString(), r.ManagerComment,
                r.CreatedAt, r.ReviewedAt))
            .ToListAsync();
        return Ok(requests);
    }

    [HttpPost("{id}/review")]
    [Authorize(Roles = "Manager")]
    public async Task<ActionResult<LeaveRequestDto>> ReviewLeave(int id, ReviewLeaveRequest request)
    {
        var leave = await _db.LeaveRequests
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (leave == null) return NotFound();
        if (leave.User.ManagerId != UserId) return Forbid();
        if (leave.Status != LeaveStatus.Pending) return BadRequest("Leave request already reviewed");

        leave.Status = request.Approved ? LeaveStatus.Approved : LeaveStatus.Rejected;
        leave.ManagerComment = request.Comment;
        leave.ReviewedAt = DateTime.UtcNow;
        leave.ReviewedById = UserId;

        if (request.Approved)
        {
            var balance = await _db.LeaveBalances
                .FirstOrDefaultAsync(b => b.UserId == leave.UserId && b.LeaveTypeId == leave.LeaveTypeId && b.Year == leave.StartDate.Year);
            if (balance != null)
                balance.UsedDays += leave.TotalDays;
        }

        await _db.SaveChangesAsync();
        return Ok(await MapLeaveRequest(id));
    }

    [HttpGet("team-calendar")]
    [Authorize]
    public async Task<ActionResult<List<TeamCalendarEntry>>> GetTeamCalendar([FromQuery] int month, [FromQuery] int year)
    {
        var startDate = new DateTime(year, month, 1);
        var endDate = startDate.AddMonths(1).AddDays(-1);

        // Get team members (same manager or direct reports)
        var currentUser = await _db.Users.FindAsync(UserId);
        if (currentUser == null) return NotFound();

        IQueryable<LeaveRequest> query;
        if (currentUser.Role == UserRole.Manager)
        {
            query = _db.LeaveRequests
                .Include(r => r.User).Include(r => r.LeaveType)
                .Where(r => (r.User.ManagerId == UserId || r.UserId == UserId)
                    && r.Status == LeaveStatus.Approved
                    && r.StartDate <= endDate && r.EndDate >= startDate);
        }
        else
        {
            query = _db.LeaveRequests
                .Include(r => r.User).Include(r => r.LeaveType)
                .Where(r => (r.User.ManagerId == currentUser.ManagerId || r.UserId == currentUser.ManagerId)
                    && r.Status == LeaveStatus.Approved
                    && r.StartDate <= endDate && r.EndDate >= startDate);
        }

        var entries = await query.Select(r => new TeamCalendarEntry(
            r.UserId, r.User.FullName, r.User.Department, r.LeaveType.Name,
            r.StartDate, r.EndDate, r.Status.ToString()
        )).ToListAsync();

        return Ok(entries);
    }

    [HttpGet("team-employees")]
    [Authorize(Roles = "Manager")]
    public async Task<ActionResult<List<UserDto>>> GetTeamEmployees()
    {
        var employees = await _db.Users
            .Where(u => u.ManagerId == UserId)
            .Select(u => new UserDto(u.Id, u.FullName, u.Email, u.Role.ToString(), u.Department, u.ManagerId))
            .ToListAsync();
        return Ok(employees);
    }

    [HttpGet("team-balances")]
    [Authorize(Roles = "Manager")]
    public async Task<ActionResult<List<EmployeeBalanceDto>>> GetTeamBalances()
    {
        var year = DateTime.UtcNow.Year;
        var employees = await _db.Users
            .Where(u => u.ManagerId == UserId)
            .Include(u => u.LeaveBalances.Where(b => b.Year == year))
                .ThenInclude(b => b.LeaveType)
            .ToListAsync();

        var result = employees.Select(e => new EmployeeBalanceDto(
            e.Id,
            e.FullName,
            e.Email,
            e.Department,
            e.LeaveBalances.Select(b => new LeaveBalanceDto(
                b.LeaveTypeId, b.LeaveType.Name, b.TotalDays, b.UsedDays, b.TotalDays - b.UsedDays
            )).ToList()
        )).ToList();

        return Ok(result);
    }

    [HttpPut("balance/{userId}/{leaveTypeId}")]
    [Authorize(Roles = "Manager")]
    public async Task<ActionResult> UpdateEmployeeBalance(int userId, int leaveTypeId, UpdateBalanceRequest request)
    {
        var employee = await _db.Users.FindAsync(userId);
        if (employee == null) return NotFound("Employee not found");
        if (employee.ManagerId != UserId) return Forbid();

        var year = DateTime.UtcNow.Year;
        var balance = await _db.LeaveBalances
            .FirstOrDefaultAsync(b => b.UserId == userId && b.LeaveTypeId == leaveTypeId && b.Year == year);

        if (balance == null)
            return NotFound("Balance not found");

        if (request.TotalDays < balance.UsedDays)
            return BadRequest($"Cannot set total below used days ({balance.UsedDays})");

        balance.TotalDays = request.TotalDays;
        await _db.SaveChangesAsync();

        return Ok(new LeaveBalanceDto(balance.LeaveTypeId, "", balance.TotalDays, balance.UsedDays, balance.TotalDays - balance.UsedDays));
    }

    [HttpPost("manager-add")]
    [Authorize(Roles = "Manager")]
    public async Task<ActionResult<LeaveRequestDto>> ManagerAddLeave(ManagerCreateLeaveRequest request)
    {
        var employee = await _db.Users.FindAsync(request.EmployeeId);
        if (employee == null) return NotFound("Employee not found");
        if (employee.ManagerId != UserId) return Forbid();

        var totalDays = (int)(request.EndDate.Date - request.StartDate.Date).TotalDays + 1;
        if (totalDays <= 0)
            return BadRequest("End date must be after start date");

        var year = request.StartDate.Year;
        var balance = await _db.LeaveBalances
            .FirstOrDefaultAsync(b => b.UserId == request.EmployeeId && b.LeaveTypeId == request.LeaveTypeId && b.Year == year);

        if (balance == null)
            return BadRequest("No leave balance found for this leave type");

        if (balance.RemainingDays < totalDays)
            return BadRequest($"Insufficient leave balance. Available: {balance.RemainingDays} days");

        var leave = new LeaveRequest
        {
            UserId = request.EmployeeId,
            LeaveTypeId = request.LeaveTypeId,
            StartDate = request.StartDate.Date,
            EndDate = request.EndDate.Date,
            TotalDays = totalDays,
            Reason = request.Reason,
            Status = LeaveStatus.Approved,
            ManagerComment = "Added by manager",
            ReviewedAt = DateTime.UtcNow,
            ReviewedById = UserId,
            CreatedAt = DateTime.UtcNow
        };

        balance.UsedDays += totalDays;

        _db.LeaveRequests.Add(leave);
        await _db.SaveChangesAsync();

        return Ok(await MapLeaveRequest(leave.Id));
    }

    [HttpPut("{id}/manager-edit")]
    [Authorize(Roles = "Manager")]
    public async Task<ActionResult<LeaveRequestDto>> ManagerEditLeave(int id, ManagerEditLeaveRequest request)
    {
        var leave = await _db.LeaveRequests
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (leave == null) return NotFound();
        if (leave.User.ManagerId != UserId) return Forbid();

        var oldTotalDays = leave.TotalDays;
        var oldLeaveTypeId = leave.LeaveTypeId;
        var oldStatus = leave.Status;
        var oldYear = leave.StartDate.Year;

        var newTotalDays = (int)(request.EndDate.Date - request.StartDate.Date).TotalDays + 1;
        if (newTotalDays <= 0)
            return BadRequest("End date must be after start date");

        var newYear = request.StartDate.Year;

        if (!Enum.TryParse<LeaveStatus>(request.Status, out var newStatus))
            return BadRequest("Invalid status");

        // Reverse old balance if it was approved
        if (oldStatus == LeaveStatus.Approved)
        {
            var oldBalance = await _db.LeaveBalances
                .FirstOrDefaultAsync(b => b.UserId == leave.UserId && b.LeaveTypeId == oldLeaveTypeId && b.Year == oldYear);
            if (oldBalance != null)
                oldBalance.UsedDays -= oldTotalDays;
        }

        // Apply new balance if new status is approved
        if (newStatus == LeaveStatus.Approved)
        {
            var newBalance = await _db.LeaveBalances
                .FirstOrDefaultAsync(b => b.UserId == leave.UserId && b.LeaveTypeId == request.LeaveTypeId && b.Year == newYear);
            if (newBalance == null)
                return BadRequest("No leave balance found for this leave type");
            if (newBalance.RemainingDays < newTotalDays)
                return BadRequest($"Insufficient leave balance. Available: {newBalance.RemainingDays} days");
            newBalance.UsedDays += newTotalDays;
        }

        leave.LeaveTypeId = request.LeaveTypeId;
        leave.StartDate = request.StartDate.Date;
        leave.EndDate = request.EndDate.Date;
        leave.TotalDays = newTotalDays;
        leave.Reason = request.Reason;
        leave.Status = newStatus;
        leave.ReviewedAt = DateTime.UtcNow;
        leave.ReviewedById = UserId;

        await _db.SaveChangesAsync();
        return Ok(await MapLeaveRequest(id));
    }

    [HttpGet("managers")]
    [AllowAnonymous]
    public async Task<ActionResult<List<UserDto>>> GetManagers()
    {
        var managers = await _db.Users
            .Where(u => u.Role == UserRole.Manager)
            .Select(u => new UserDto(u.Id, u.FullName, u.Email, u.Role.ToString(), u.Department, u.ManagerId))
            .ToListAsync();
        return Ok(managers);
    }

    private async Task<LeaveRequestDto> MapLeaveRequest(int id)
    {
        var r = await _db.LeaveRequests
            .Include(r => r.User).Include(r => r.LeaveType)
            .FirstAsync(r => r.Id == id);
        return new LeaveRequestDto(
            r.Id, r.UserId, r.User.FullName, r.User.Department,
            r.LeaveTypeId, r.LeaveType.Name,
            r.StartDate, r.EndDate, r.TotalDays,
            r.Reason, r.Status.ToString(), r.ManagerComment,
            r.CreatedAt, r.ReviewedAt);
    }
}

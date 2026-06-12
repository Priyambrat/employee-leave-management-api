namespace backend.DTOs;

public record CreateLeaveRequest(int LeaveTypeId, DateTime StartDate, DateTime EndDate, string Reason);
public record ManagerCreateLeaveRequest(int EmployeeId, int LeaveTypeId, DateTime StartDate, DateTime EndDate, string Reason);
public record ManagerEditLeaveRequest(int LeaveTypeId, DateTime StartDate, DateTime EndDate, string Reason, string Status);
public record ReviewLeaveRequest(bool Approved, string? Comment);

public record LeaveRequestDto(
    int Id,
    int UserId,
    string UserName,
    string Department,
    int LeaveTypeId,
    string LeaveTypeName,
    DateTime StartDate,
    DateTime EndDate,
    int TotalDays,
    string Reason,
    string Status,
    string? ManagerComment,
    DateTime CreatedAt,
    DateTime? ReviewedAt
);

public record LeaveBalanceDto(
    int LeaveTypeId,
    string LeaveTypeName,
    int TotalDays,
    int UsedDays,
    int RemainingDays
);

public record LeaveTypeDto(int Id, string Name, int DefaultDays);

public record UpdateBalanceRequest(int TotalDays);

public record EmployeeBalanceDto(
    int UserId,
    string UserName,
    string Email,
    string Department,
    List<LeaveBalanceDto> Balances
);

public record TeamCalendarEntry(
    int UserId,
    string UserName,
    string Department,
    string LeaveType,
    DateTime StartDate,
    DateTime EndDate,
    string Status
);

namespace backend.DTOs;

public record LoginRequest(string Email, string Password);
public record LoginResponse(string Token, UserDto User);
public record RegisterRequest(string FullName, string Email, string Password, string Department, int? ManagerId);

public record ManagerAddEmployeeRequest(string FullName, string Email, string Password, string Department);
public record AddEmployeeResponse(UserDto User, string Email, string Password);

public record UserDto(int Id, string FullName, string Email, string Role, string Department, int? ManagerId);

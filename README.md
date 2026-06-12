# Employee Leave Management — Backend API

A .NET 8 ASP.NET Core Web API for managing employee leave requests across three roles: Employee, Manager, and HR.

## Tech Stack

- **.NET 8** / ASP.NET Core Web API
- **Entity Framework Core** with SQL Server
- **JWT Authentication** with role-based access control
- **3 Roles:** Employee · Manager · HR

## Features

### Employee
- Apply for leave (Annual, Sick, Casual, etc.) with date range and reason
- View personal leave balance per leave type per year
- Track leave request history and status (Pending / Approved / Rejected)

### Manager
- View all pending leave requests from team members
- Approve or reject requests with optional comments
- Access team leave calendar to plan around absences

### HR
- Manage employees and their leave balances
- Configure leave types and default days
- View organisation-wide leave reports

## Getting Started

### Prerequisites
- .NET 8 SDK
- SQL Server

### Setup

1. Clone the repo
   ```bash
   git clone https://github.com/Priyambrat/employee-leave-management-api.git
   cd employee-leave-management-api
   ```

2. Update `appsettings.json` with your connection string and JWT secret

3. Apply migrations
   ```bash
   dotnet ef database update
   ```

4. Run
   ```bash
   dotnet run
   ```

## API Endpoints

| Method | Endpoint | Role | Description |
|--------|----------|------|-------------|
| POST | `/api/auth/register` | Public | Register user |
| POST | `/api/auth/login` | Public | Login, receive JWT |
| GET | `/api/leave/types` | All | Get leave types |
| GET | `/api/leave/balance` | Employee | My leave balances |
| POST | `/api/leave/apply` | Employee | Apply for leave |
| GET | `/api/leave/my-requests` | Employee | My leave history |
| GET | `/api/leave/pending` | Manager/HR | Pending approvals |
| PUT | `/api/leave/{id}/approve` | Manager/HR | Approve leave |
| PUT | `/api/leave/{id}/reject` | Manager/HR | Reject with comment |

## Project Structure

```
backend/
├── Controllers/       # AuthController, LeaveController
├── Models/            # User, LeaveRequest, LeaveType, LeaveBalance
├── DTOs/              # Request/response models
├── Data/              # AppDbContext
├── Migrations/        # EF Core migrations
└── Program.cs
```

## License

MIT

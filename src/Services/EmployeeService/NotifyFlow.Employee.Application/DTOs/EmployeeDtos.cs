namespace NotifyFlow.Employee.Application.DTOs;

public sealed record EmployeeDto(
    Guid Id,
    string FullName,
    string Email,
    string Department,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record CreateEmployeeRequest(
    string FullName,
    string Email,
    string Department);

public sealed record UpdateEmployeeRequest(
    string FullName,
    string Department,
    bool IsActive);


namespace CompanyCRM.Application.Modules.Identity.DTOs;

public record LoginRequest(string Email, string? Password);

public record AuthResponseDto(
    string Token,
    DateTimeOffset ExpiresAt,
    EmployeeProfileDto User,
    string Role,
    IReadOnlyList<string> Permissions,
    string? RefreshToken = null
);

public record RefreshTokenRequest(string RefreshToken);

public record CurrentUserDto(
    Guid Id,
    string FullName,
    string Email,
    string? AvatarUrl,
    string Department,
    string JobTitle,
    SeniorityRank SeniorityRank,
    AppRole Role,
    IReadOnlyList<string> Permissions,
    string? LayoutPreferencesJson
);

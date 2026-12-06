namespace FamilyPlanner.Application.DTOs;

public sealed record UserDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    string Role,
    Guid? FamilyMemberId
);

public sealed record LoginRequestDto(
    string Email,
    string Password,
    bool KeepLoggedIn
);

public sealed record RegisterUserDto(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string Role,
    Guid? FamilyMemberId
);

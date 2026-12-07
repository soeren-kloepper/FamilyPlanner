using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IUserService
{
    Task<UserDto?> AuthenticateAsync(string email, string password, CancellationToken cancellationToken = default);

    Task<UserDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<UserDto> RegisterAsync(RegisterUserDto dto, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string email, CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken = default);

    Task ChangeEmailAsync(Guid userId, string currentPassword, string newEmail, CancellationToken cancellationToken = default);
}

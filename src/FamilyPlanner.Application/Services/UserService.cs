using System.Security.Cryptography;
using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class UserService : IUserService
{
    private readonly IAppDbContext _db;
    private readonly ILogger<UserService> _logger;

    public UserService(
        IAppDbContext db,
        ILogger<UserService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<UserDto?> AuthenticateAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        string normalized = email.Trim().ToLower();
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalized && u.IsActive, cancellationToken);

        if (user is null)
        {
            _logger.LogWarning("Anmeldung fehlgeschlagen: Kein Benutzer mit E-Mail '{Email}' gefunden.", email);
            return null;
        }

        if (!VerifyPassword(password, user.PasswordHash))
        {
            _logger.LogWarning("Anmeldung fehlgeschlagen: Ungültiges Passwort für '{Email}'.", email);
            return null;
        }

        _logger.LogInformation("Benutzer '{Email}' erfolgreich authentifiziert.", user.Email);
        return MapToDto(user);
    }

    public async Task<UserDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        return MapToDto(user);
    }

    public async Task<UserDto> RegisterAsync(RegisterUserDto dto, CancellationToken cancellationToken = default)
    {
        string normalized = dto.Email.Trim().ToLower();
        bool exists = await _db.Users.AnyAsync(u => u.Email.ToLower() == normalized, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException($"Ein Benutzer mit der E-Mail-Adresse '{dto.Email}' existiert bereits.");
        }

        User user = new()
        {
            Email = normalized,
            PasswordHash = HashPassword(dto.Password),
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            Role = string.IsNullOrWhiteSpace(dto.Role) ? "User" : dto.Role.Trim(),
            FamilyMemberId = dto.FamilyMemberId,
            IsActive = true
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Neuer Benutzer '{Email}' registriert.", user.Email);
        return MapToDto(user);
    }

    public async Task<bool> ExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        string normalized = email.Trim().ToLower();
        return await _db.Users.AnyAsync(u => u.Email.ToLower() == normalized, cancellationToken);
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(currentPassword))
        {
            throw new ArgumentException("Das aktuelle Passwort darf nicht leer sein.", nameof(currentPassword));
        }

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            throw new ArgumentException("Das neue Passwort muss mindestens 6 Zeichen lang sein.", nameof(newPassword));
        }

        User? user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, cancellationToken);
        if (user is null)
        {
            throw new InvalidOperationException("Der angemeldete Benutzer wurde nicht gefunden.");
        }

        if (!VerifyPassword(currentPassword, user.PasswordHash))
        {
            _logger.LogWarning("Passwortänderung fehlgeschlagen: Ungültiges aktuelles Passwort für Benutzer {UserId}.", userId);
            throw new InvalidOperationException("Das aktuelle Passwort ist nicht korrekt.");
        }

        user.PasswordHash = HashPassword(newPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Passwort für Benutzer '{Email}' erfolgreich geändert.", user.Email);
    }

    public async Task ChangeEmailAsync(
        Guid userId,
        string currentPassword,
        string newEmail,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(currentPassword))
        {
            throw new ArgumentException("Das aktuelle Passwort darf nicht leer sein.", nameof(currentPassword));
        }

        string normalized = newEmail.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || !normalized.Contains('@') || !normalized.Contains('.'))
        {
            throw new ArgumentException("Bitte gib eine gültige E-Mail-Adresse ein.", nameof(newEmail));
        }

        User? user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, cancellationToken);
        if (user is null)
        {
            throw new InvalidOperationException("Der angemeldete Benutzer wurde nicht gefunden.");
        }

        if (!VerifyPassword(currentPassword, user.PasswordHash))
        {
            _logger.LogWarning("E-Mail-Änderung fehlgeschlagen: Ungültiges Passwort für Benutzer {UserId}.", userId);
            throw new InvalidOperationException("Das aktuelle Passwort ist nicht korrekt.");
        }

        if (string.Equals(user.Email, normalized, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Die neue E-Mail-Adresse entspricht bereits deiner aktuellen Adresse.");
        }

        bool emailInUse = await _db.Users.AnyAsync(
            u => u.Email.ToLower() == normalized && u.Id != userId,
            cancellationToken);
        if (emailInUse)
        {
            throw new InvalidOperationException($"Die E-Mail-Adresse '{normalized}' wird bereits verwendet.");
        }

        string previousEmail = user.Email;
        user.Email = normalized;
        user.UpdatedAt = DateTime.UtcNow;

        // Verknüpftes Familienmitglied synchron halten, falls dort dieselbe E-Mail hinterlegt war
        if (user.FamilyMemberId.HasValue)
        {
            FamilyMember? member = await _db.FamilyMembers.FirstOrDefaultAsync(
                m => m.Id == user.FamilyMemberId.Value,
                cancellationToken);
            if (member is not null &&
                (string.IsNullOrWhiteSpace(member.Email) ||
                 string.Equals(member.Email, previousEmail, StringComparison.OrdinalIgnoreCase)))
            {
                member.Email = normalized;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("E-Mail-Adresse für Benutzer {UserId} von '{OldEmail}' auf '{NewEmail}' geändert.", userId, previousEmail, normalized);
    }

    public static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool VerifyPassword(string password, string storedHash)
    {
        var parts = storedHash.Split('.');
        if (parts.Length != 2)
        {
            return false;
        }

        byte[] salt = Convert.FromBase64String(parts[0]);
        byte[] hash = Convert.FromBase64String(parts[1]);

        byte[] testHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(hash, testHash);
    }

    private static UserDto MapToDto(User u)
    {
        return new UserDto(
            u.Id,
            u.Email,
            u.FirstName,
            u.LastName,
            u.Role,
            u.FamilyMemberId
        );
    }
}

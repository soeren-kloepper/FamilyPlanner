using System.Security.Claims;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Infrastructure.Persistence;
using FamilyPlanner.Shared.Helpers;
using FamilyPlanner.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace FamilyPlanner.Web.EndpointDefinitions;

public sealed class AuthenticationEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        app.MapPost("api/auth/login", (Delegate)LoginAsync);
        app.MapPost("api/auth/refresh", (Delegate)RefreshAsync);
        app.MapPost("api/auth/logout", (Delegate)LogoutAsync).RequireAuthorization();
        app.MapPost("api/auth/change-password", (Delegate)ChangePasswordAsync).RequireAuthorization();
        app.MapPost("api/auth/change-email", (Delegate)ChangeEmailAsync).RequireAuthorization();
        app.MapGet("api/auth/me", (Delegate)GetCurrentUserAsync);
        app.MapGet("api/auth/login-hint", (Delegate)GetLoginHintStatusAsync);

        app.MapGet("api/auth/invitation/{token}", (Delegate)GetInvitationInfoAsync);
        app.MapPost("api/auth/accept-invitation", (Delegate)AcceptInvitationAsync);

        app.MapGet("auth/google-connect", (Delegate)GoogleConnect);
    }

    private static async Task<IResult> LoginAsync(
        LoginRequestDto dto,
        IUserService userSrv,
        AppDbContext db,
        JwtTokenService jwtService,
        CancellationToken ct)
    {
        var userDto = await userSrv.AuthenticateAsync(dto.Email, dto.Password, ct);
        if (userDto is null)
        {
            return Results.Unauthorized();
        }

        User? user = await db.Users.FirstOrDefaultAsync(u => u.Id == userDto.Id && u.IsActive, ct);
        if (user is null)
        {
            return Results.Unauthorized();
        }

        user.LastLoginAt = DateTime.UtcNow;

        DateTime refreshExpiresAt = dto.KeepLoggedIn
            ? DateTime.UtcNow.AddDays(30)
            : DateTime.UtcNow.AddHours(24);

        return Results.Ok(await IssueTokensAsync(user, refreshExpiresAt, db, jwtService, ct));
    }

    private static async Task<IResult> GetLoginHintStatusAsync(
        AppDbContext db,
        Microsoft.Extensions.Options.IOptions<ImprintConfig> imprintOptions,
        CancellationToken ct)
    {
        User? defaultAdmin = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.IsActive && u.Role.ToLower() == "admin" && u.Email.ToLower() == "admin@familyplanner.local",
                ct);

        bool showHint = defaultAdmin is not null &&
            !defaultAdmin.LastLoginAt.HasValue &&
            string.IsNullOrWhiteSpace(defaultAdmin.AppRefreshToken) &&
            UserService.VerifyPassword("Admin123!", defaultAdmin.PasswordHash);

        return Results.Ok(new LoginHintStatusDto(showHint, imprintOptions.Value.Enabled));
    }

    private static async Task<IResult> RefreshAsync(
        RefreshTokenRequestDto dto,
        AppDbContext db,
        JwtTokenService jwtService,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.RefreshToken))
        {
            return Results.Unauthorized();
        }

        User? user = await db.Users.FirstOrDefaultAsync(
            u => u.AppRefreshToken == dto.RefreshToken &&
                 u.AppRefreshTokenExpiresAt.HasValue &&
                 u.AppRefreshTokenExpiresAt.Value > DateTime.UtcNow &&
                 u.IsActive,
            ct);

        if (user is null)
        {
            return Results.Unauthorized();
        }

        DateTime refreshExpiresAt = user.AppRefreshTokenExpiresAt!.Value;
        return Results.Ok(await IssueTokensAsync(user, refreshExpiresAt, db, jwtService, ct));
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext http,
        AppDbContext db,
        CancellationToken ct)
    {
        if (Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid userId))
        {
            User? user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user is not null)
            {
                user.AppRefreshToken = null;
                user.AppRefreshTokenExpiresAt = null;
                await db.SaveChangesAsync(ct);
            }
        }

        return Results.NoContent();
    }

    private static async Task<IResult> ChangePasswordAsync(
        ChangePasswordRequestDto dto,
        HttpContext http,
        IUserService userSrv,
        CancellationToken ct)
    {
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            await userSrv.ChangePasswordAsync(userId, dto.CurrentPassword, dto.NewPassword, ct);
            return Results.NoContent();
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ex.Message);
        }
    }

    private static async Task<IResult> ChangeEmailAsync(
        ChangeEmailRequestDto dto,
        HttpContext http,
        IUserService userSrv,
        AppDbContext db,
        JwtTokenService jwtService,
        CancellationToken ct)
    {
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid userId))
        {
            return Results.Unauthorized();
        }

        try
        {
            await userSrv.ChangeEmailAsync(userId, dto.CurrentPassword, dto.NewEmail, ct);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ex.Message);
        }

        User? user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
        if (user is null)
        {
            return Results.Unauthorized();
        }

        DateTime refreshExpiresAt = user.AppRefreshTokenExpiresAt.HasValue && user.AppRefreshTokenExpiresAt.Value > DateTime.UtcNow
            ? user.AppRefreshTokenExpiresAt.Value
            : DateTime.UtcNow.AddHours(24);

        return Results.Ok(await IssueTokensAsync(user, refreshExpiresAt, db, jwtService, ct));
    }

    private static async Task<IResult> GetCurrentUserAsync(HttpContext http, AppDbContext db, CancellationToken ct)
    {
        if (http.User.Identity?.IsAuthenticated != true)
        {
            return Results.Ok(new AuthUserDto(false));
        }

        Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid userId);
        User? user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

        string? groupName = null;
        if (user?.FamilyGroupId is Guid groupId)
        {
            groupName = await db.FamilyGroups
                .Where(g => g.Id == groupId)
                .Select(g => g.Name)
                .FirstOrDefaultAsync(ct);
        }

        bool hasGoogleConnected = user is not null &&
            (!string.IsNullOrWhiteSpace(user.GoogleRefreshToken) || !string.IsNullOrWhiteSpace(user.GoogleAccessToken));

        AuthUserDto result = new(
            IsAuthenticated: true,
            UserId: http.User.FindFirstValue(ClaimTypes.NameIdentifier),
            Email: http.User.FindFirstValue(ClaimTypes.Email),
            Name: http.User.FindFirstValue(ClaimTypes.Name),
            Role: http.User.FindFirstValue(ClaimTypes.Role),
            FamilyMemberId: http.User.FindFirstValue("FamilyMemberId"),
            FamilyGroupId: user?.FamilyGroupId?.ToString(),
            FamilyGroupName: groupName,
            HasGoogleCalendarConnected: hasGoogleConnected);

        return Results.Ok(result);
    }

    private static async Task<IResult> GetInvitationInfoAsync(string token, AppDbContext db, CancellationToken ct)
    {
        FamilyInvitation? invitation = await db.FamilyInvitations
            .AsNoTracking()
            .Include(i => i.FamilyGroup)
            .FirstOrDefaultAsync(i => i.Token == token && !i.IsAccepted && i.ExpiresAt > DateTime.UtcNow, ct);

        if (invitation is null)
        {
            return Results.Ok(new InvitationInfoDto(false));
        }

        string? memberName = await db.FamilyMembers
            .AsNoTracking()
            .Where(m => m.FamilyGroupId == invitation.FamilyGroupId &&
                        m.Email != null &&
                        m.Email.ToLower() == invitation.Email.ToLower())
            .Select(m => m.Name)
            .FirstOrDefaultAsync(ct);

        return Results.Ok(new InvitationInfoDto(
            IsValid: true,
            Email: invitation.Email,
            FamilyGroupName: invitation.FamilyGroup?.Name,
            MemberName: memberName));
    }

    private static async Task<IResult> AcceptInvitationAsync(
        AcceptInvitationRequestDto dto,
        AppDbContext db,
        JwtTokenService jwtService,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.Token) || string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 6)
        {
            return Results.BadRequest("Das Passwort muss mindestens 6 Zeichen lang sein.");
        }

        FamilyInvitation? invitation = await db.FamilyInvitations
            .FirstOrDefaultAsync(i => i.Token == dto.Token && !i.IsAccepted && i.ExpiresAt > DateTime.UtcNow, ct);

        if (invitation is null)
        {
            return Results.BadRequest("Der Einladungslink ist ungültig oder abgelaufen.");
        }

        string email = invitation.Email.Trim().ToLowerInvariant();
        User? user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email, ct);

        FamilyMember? member = await db.FamilyMembers.FirstOrDefaultAsync(
            m => m.FamilyGroupId == invitation.FamilyGroupId &&
                 m.Email != null &&
                 m.Email.ToLower() == email,
            ct);

        string firstName = !string.IsNullOrWhiteSpace(dto.FirstName)
            ? dto.FirstName.Trim()
            : (member?.Name ?? email.Split('@')[0]);
        string lastName = dto.LastName?.Trim() ?? string.Empty;

        if (member is null)
        {
            member = new FamilyMember
            {
                FamilyGroupId = invitation.FamilyGroupId,
                Name = firstName,
                Role = "Mitglied",
                ColorHex = "#2196F3",
                Icon = "Face",
                Email = email,
                IsActive = true
            };
            db.FamilyMembers.Add(member);
        }

        if (user is null)
        {
            user = new User
            {
                Email = email,
                PasswordHash = UserService.HashPassword(dto.Password),
                FirstName = firstName,
                LastName = lastName,
                Role = "User",
                IsActive = true,
                FamilyGroupId = invitation.FamilyGroupId,
                FamilyMemberId = member.Id
            };
            db.Users.Add(user);
        }
        else
        {
            user.PasswordHash = UserService.HashPassword(dto.Password);
            user.FirstName = firstName;
            user.LastName = lastName;
            user.FamilyGroupId = invitation.FamilyGroupId;
            user.FamilyMemberId = member.Id;
            user.IsActive = true;
        }

        invitation.IsAccepted = true;
        invitation.AcceptedAt = DateTime.UtcNow;

        DateTime refreshExpiresAt = DateTime.UtcNow.AddHours(24);
        return Results.Ok(await IssueTokensAsync(user, refreshExpiresAt, db, jwtService, ct));
    }

    private static IResult GoogleConnect(
        string? access_token,
        IConfiguration configuration,
        JwtTokenService jwtService)
    {
        string? clientId = configuration["GoogleCalendar:ClientId"];
        string? clientSecret = configuration["GoogleCalendar:ClientSecret"];

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            return Results.Redirect("/kalender?googleError=not_configured");
        }

        ClaimsPrincipal? principal = !string.IsNullOrWhiteSpace(access_token)
            ? jwtService.ValidateAccessToken(access_token)
            : null;

        string? userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Results.Redirect(ReturnUrlHelper.BuildLoginUrl("/kalender"));
        }

        AuthenticationProperties props = new()
        {
            RedirectUri = "/kalender?googleConnected=1"
        };
        props.Items["fp_user_id"] = userId;

        return Results.Challenge(props, ["Google"]);
    }

    private static async Task<AuthTokenResponseDto> IssueTokensAsync(
        User user,
        DateTime refreshExpiresAt,
        AppDbContext db,
        JwtTokenService jwtService,
        CancellationToken ct)
    {
        if (!user.FamilyGroupId.HasValue || !await db.FamilyGroups.AnyAsync(g => g.Id == user.FamilyGroupId.Value, ct))
        {
            Guid? existingGroupId = await db.FamilyGroups.Select(g => (Guid?)g.Id).FirstOrDefaultAsync(ct);
            if (existingGroupId.HasValue)
            {
                user.FamilyGroupId = existingGroupId.Value;
            }
            else
            {
                FamilyGroup group = new()
                {
                    Name = string.IsNullOrWhiteSpace(user.LastName) ? $"Familie {user.FirstName}" : $"Familie {user.LastName}",
                    CreatedByUserId = user.Id
                };
                db.FamilyGroups.Add(group);
                user.FamilyGroupId = group.Id;
            }
        }

        (string accessToken, DateTime accessExpiresAt) = jwtService.CreateAccessToken(user);
        string refreshToken = jwtService.CreateRefreshToken();

        user.AppRefreshToken = refreshToken;
        user.AppRefreshTokenExpiresAt = refreshExpiresAt;
        await db.SaveChangesAsync(ct);

        string? groupName = user.FamilyGroupId.HasValue
            ? await db.FamilyGroups.Where(g => g.Id == user.FamilyGroupId.Value).Select(g => g.Name).FirstOrDefaultAsync(ct)
            : null;

        bool hasGoogleConnected = !string.IsNullOrWhiteSpace(user.GoogleRefreshToken) || !string.IsNullOrWhiteSpace(user.GoogleAccessToken);

        AuthUserDto authUser = new(
            IsAuthenticated: true,
            UserId: user.Id.ToString(),
            Email: user.Email,
            Name: $"{user.FirstName} {user.LastName}".Trim(),
            Role: user.Role,
            FamilyMemberId: user.FamilyMemberId?.ToString(),
            FamilyGroupId: user.FamilyGroupId?.ToString(),
            FamilyGroupName: groupName,
            HasGoogleCalendarConnected: hasGoogleConnected);

        return new AuthTokenResponseDto(
            accessToken,
            refreshToken,
            accessExpiresAt,
            refreshExpiresAt,
            authUser);
    }
}

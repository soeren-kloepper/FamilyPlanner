using System.Security.Claims;

namespace FamilyPlanner.Application.DTOs;

/// <summary>
/// Anfrage zum Import eines Rezepts über eine URL.
/// </summary>
public sealed record ImportRecipeUrlRequestDto(string Url);

/// <summary>
/// Anfrage zum Import eines Rezepts über HTML-Quellcode.
/// </summary>
public sealed record ImportRecipeHtmlRequestDto(string Html, string? SourceUrl = null);

/// <summary>
/// Anfrage zum Anpassen eines Vorratsbestands.
/// </summary>
public sealed record AdjustStockRequestDto(decimal Amount);

/// <summary>
/// Anfrage zum Abziehen von Rezeptzutaten aus dem Vorrat.
/// </summary>
public sealed record DeductIngredientsRequestDto(List<RecipeIngredientDto> Ingredients, decimal ServingsRatio = 1.0m);

/// <summary>
/// Anfrage zum Kochen eines Rezepts mit optionaler Portionsanzahl.
/// </summary>
public sealed record CookRecipeRequestDto(int Servings = 4);

/// <summary>
/// Anfrage zum Setzen des Kaufstatus eines Einkaufslisten-Artikels.
/// </summary>
public sealed record SetPurchasedStatusRequestDto(bool IsPurchased);

/// <summary>
/// Aktuell angemeldeter Benutzer für den WebAssembly-Client.
/// </summary>
public sealed record AuthUserDto(
    bool IsAuthenticated,
    string? UserId = null,
    string? Email = null,
    string? Name = null,
    string? Role = null,
    string? FamilyMemberId = null,
    string? FamilyGroupId = null,
    string? FamilyGroupName = null,
    bool HasGoogleCalendarConnected = false
);

public sealed record AuthTokenResponseDto(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAt,
    DateTime RefreshTokenExpiresAt,
    AuthUserDto User
);

public sealed record RefreshTokenRequestDto(string RefreshToken);

public sealed record InvitationInfoDto(
    bool IsValid,
    string? Email = null,
    string? FamilyGroupName = null,
    string? MemberName = null
);

public sealed record AcceptInvitationRequestDto(
    string Token,
    string Password,
    string? FirstName = null,
    string? LastName = null
);

/// <summary>
/// Anfrage zum Ändern des eigenen Passworts.
/// </summary>
public sealed record ChangePasswordRequestDto(
    string CurrentPassword,
    string NewPassword
);

/// <summary>
/// Anfrage zum Ändern der eigenen E-Mail-Adresse.
/// </summary>
public sealed record ChangeEmailRequestDto(
    string CurrentPassword,
    string NewEmail
);

/// <summary>
/// Gibt an, ob der Hinweis zum Standard-Admin und der Impressum-Link auf der Anmeldeseite angezeigt werden sollen.
/// </summary>
public sealed record LoginHintStatusDto(bool ShowDefaultAdminHint, bool ShowImprint = false);

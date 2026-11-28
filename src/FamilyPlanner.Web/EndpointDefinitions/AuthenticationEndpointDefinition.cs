using System.Security.Claims;
using FamilyPlanner.Application.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace FamilyPlanner.Web.EndpointDefinitions;

public sealed class AuthenticationEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        app.MapPost("auth/login", (Delegate)LoginAsync);
        app.MapGet("auth/logout", (Delegate)LogoutAsync);
        app.MapPost("auth/logout", (Delegate)LogoutAsync);
    }

    private static async Task<IResult> LoginAsync(HttpContext http, IUserService userSrv)
    {
        var form = await http.Request.ReadFormAsync();
        string email = form["Email"].ToString();
        string password = form["Password"].ToString();
        string keepLoggedIn = form["KeepLoggedIn"].ToString();

        var user = await userSrv.AuthenticateAsync(email, password);
        if (user is null)
        {
            return Results.Redirect("/anmelden?error=1");
        }

        TimeSpan lifetime = keepLoggedIn == "on" || keepLoggedIn == "true"
            ? TimeSpan.FromDays(30)
            : TimeSpan.FromDays(1);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, $"{user.FirstName} {user.LastName}".Trim()),
            new(ClaimTypes.Role, user.Role)
        };

        if (user.FamilyMemberId.HasValue)
        {
            claims.Add(new Claim("FamilyMemberId", user.FamilyMemberId.Value.ToString()));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        var authProperties = new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.Add(lifetime)
        };

        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, authProperties);

        return Results.Redirect("/");
    }

    private static async Task<IResult> LogoutAsync(HttpContext http)
    {
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Redirect("/anmelden");
    }
}

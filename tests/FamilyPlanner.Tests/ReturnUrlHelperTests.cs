using FamilyPlanner.Shared.Helpers;

namespace FamilyPlanner.Tests;

public sealed class ReturnUrlHelperTests
{
    [Theory]
    [InlineData("anmelden", true)]
    [InlineData("/anmelden", true)]
    [InlineData("/anmelden/", true)]
    [InlineData("ANMELDEN?returnUrl=%2Fkalender", true)]
    [InlineData("/anmelden#top", true)]
    [InlineData("kalender", false)]
    [InlineData("/kalender?ref=anmelden", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsLoginRoute_ShouldMatchOnlyLoginPath(string? path, bool expected)
    {
        bool actual = ReturnUrlHelper.IsLoginRoute(path);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("einladung", true)]
    [InlineData("/einladung?token=abc", true)]
    [InlineData("kalender", false)]
    [InlineData(null, false)]
    public void IsInvitationRoute_ShouldMatchOnlyInvitationPath(string? path, bool expected)
    {
        bool actual = ReturnUrlHelper.IsInvitationRoute(path);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("/kalender", "/kalender")]
    [InlineData("/kalender?view=week&simplified=true", "/kalender?view=week&simplified=true")]
    [InlineData("/rezepte/11111111-1111-1111-1111-111111111111", "/rezepte/11111111-1111-1111-1111-111111111111")]
    [InlineData("/einkaufsliste?filter=open#section", "/einkaufsliste?filter=open#section")]
    [InlineData("/", "/")]
    [InlineData("", "/")]
    [InlineData("   ", "/")]
    [InlineData(null, "/")]
    [InlineData("https://evil.example/phish", "/")]
    [InlineData("http://evil.example/phish", "/")]
    [InlineData("//evil.example/phish", "/")]
    [InlineData("/\\evil.example/phish", "/")]
    [InlineData("kalender", "/")]
    [InlineData("/anmelden", "/")]
    [InlineData("/anmelden?returnUrl=%2Fkalender", "/")]
    [InlineData("/kalender\r\nLocation: https://evil.example", "/")]
    public void SanitizeReturnUrl_ShouldAllowOnlySafeLocalPaths(string? input, string expected)
    {
        string actual = ReturnUrlHelper.SanitizeReturnUrl(input);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("https://localhost/anmelden?returnUrl=%2Fkalender", "/kalender")]
    [InlineData("https://localhost/anmelden?returnUrl=%2Fkalender%3Fview%3Dweek%26simplified%3Dtrue", "/kalender?view=week&simplified=true")]
    [InlineData("https://localhost/anmelden?foo=1&returnUrl=%2Frezepte%2F11111111-1111-1111-1111-111111111111#details", "/rezepte/11111111-1111-1111-1111-111111111111")]
    [InlineData("https://localhost/anmelden?returnUrl=https%3A%2F%2Fevil.example", "/")]
    [InlineData("https://localhost/anmelden?returnUrl=%2F%2Fevil.example", "/")]
    [InlineData("https://localhost/anmelden?returnUrl=%2Fanmelden", "/")]
    [InlineData("https://localhost/anmelden", "/")]
    [InlineData("", "/")]
    [InlineData(null, "/")]
    public void ExtractReturnUrlFromUri_ShouldDecodeAndValidateReturnUrl(string? uri, string expected)
    {
        string actual = ReturnUrlHelper.ExtractReturnUrlFromUri(uri);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("kalender", true, "/anmelden?returnUrl=%2Fkalender")]
    [InlineData("/kalender?view=week", true, "/anmelden?returnUrl=%2Fkalender%3Fview%3Dweek")]
    [InlineData("rezepte/11111111-1111-1111-1111-111111111111", true, "/anmelden?returnUrl=%2Frezepte%2F11111111-1111-1111-1111-111111111111")]
    [InlineData("", true, "/anmelden")]
    [InlineData("/", true, "/anmelden")]
    [InlineData("anmelden", true, "/anmelden")]
    [InlineData("//evil.example", true, "/anmelden")]
    [InlineData("kalender", false, "/anmelden")]
    public void BuildLoginUrl_ShouldAppendSafeEncodedReturnUrlWhenRequested(
        string currentPathAndQuery,
        bool preserveReturnUrl,
        string expected)
    {
        string actual = ReturnUrlHelper.BuildLoginUrl(currentPathAndQuery, preserveReturnUrl);

        Assert.Equal(expected, actual);
    }
}

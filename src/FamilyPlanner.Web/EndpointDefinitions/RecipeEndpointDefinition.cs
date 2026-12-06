using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Web.Hubs;

namespace FamilyPlanner.Web.EndpointDefinitions;

/// <summary>
/// REST-Endpunkte für Rezepte und den Rezept-Import.
/// </summary>
public sealed class RecipeEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/recipes")
            .RequireAuthorization();

        group.MapGet("", GetAllAsync);
        group.MapGet("{id:guid}", GetByIdAsync);
        group.MapPost("", CreateAsync);
        group.MapPut("{id:guid}", UpdateAsync);
        group.MapPatch("{id:guid}/notes", UpdatePersonalNotesAsync);
        group.MapPut("{id:guid}/ratings", SetRatingAsync);
        group.MapDelete("{id:guid}", DeleteAsync);
        group.MapPost("{id:guid}/cook", CookRecipeAsync);
        group.MapPost("{id:guid}/add-missing-to-shopping-list", AddMissingToShoppingListAsync);
        group.MapPost("import/url", ImportFromUrlAsync);
        group.MapPost("import/html", ImportFromHtmlAsync);
        group.MapPost("upload-image", UploadImageAsync).DisableAntiforgery();
    }

    private static async Task<IResult> GetAllAsync(
        string? searchTerm,
        RecipeCategory? category,
        IRecipeService recipeSrv,
        CancellationToken cancellationToken)
    {
        var recipes = await recipeSrv.GetAllAsync(searchTerm, category, cancellationToken);
        return Results.Ok(recipes);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid id,
        IRecipeService recipeSrv,
        CancellationToken cancellationToken)
    {
        var recipe = await recipeSrv.GetByIdAsync(id, cancellationToken);
        return recipe is not null ? Results.Ok(recipe) : Results.NotFound();
    }

    private static async Task<IResult> CreateAsync(
        CreateRecipeDto dto,
        IRecipeService recipeSrv,
        IPushNotificationService pushSrv,
        CancellationToken cancellationToken)
    {
        var created = await recipeSrv.CreateAsync(dto, cancellationToken);
        await pushSrv.SendAsync("Neues Rezept", $"Rezept '{created.Title}' wurde gespeichert.", "recipe", cancellationToken);
        return Results.Created($"/api/recipes/{created.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateRecipeDto dto,
        IRecipeService recipeSrv,
        CancellationToken cancellationToken)
    {
        var updated = await recipeSrv.UpdateAsync(id, dto, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> UpdatePersonalNotesAsync(
        Guid id,
        UpdateRecipeNotesDto dto,
        IRecipeService recipeSrv,
        CancellationToken cancellationToken)
    {
        var updated = await recipeSrv.UpdatePersonalNotesAsync(id, dto.PersonalNotes, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> SetRatingAsync(
        Guid id,
        SetRecipeRatingDto dto,
        IRecipeService recipeSrv,
        CancellationToken cancellationToken)
    {
        var updated = await recipeSrv.SetRatingAsync(id, dto, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        IRecipeService recipeSrv,
        CancellationToken cancellationToken)
    {
        bool deleted = await recipeSrv.DeleteAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> CookRecipeAsync(
        Guid id,
        CookRecipeRequestDto request,
        IRecipeService recipeSrv,
        IPushNotificationService pushSrv,
        CancellationToken cancellationToken)
    {
        var result = await recipeSrv.CookRecipeAsync(id, request.Servings, cancellationToken);
        await pushSrv.SendAsync("Gekocht", $"'{result.RecipeTitle}' wurde gekocht.", "recipe", cancellationToken);
        return Results.Ok(result);
    }

    private static async Task<IResult> UploadImageAsync(
        IFormFile file,
        IWebHostEnvironment env,
        CancellationToken cancellationToken)
    {
        if (file.Length == 0 || file.Length > 10 * 1024 * 1024)
        {
            return Results.BadRequest("Ungültige Dateigröße (max. 10 MB).");
        }

        string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        string[] allowedExtensions = [".jpg", ".jpeg", ".png", ".webp", ".gif"];
        if (!allowedExtensions.Contains(ext))
        {
            return Results.BadRequest("Nur JPG, PNG, WebP oder GIF erlaubt.");
        }

        string webRoot = string.IsNullOrWhiteSpace(env.WebRootPath)
            ? Path.Combine(env.ContentRootPath, "wwwroot")
            : env.WebRootPath;

        string uploadDir = Path.Combine(webRoot, "uploads", "recipes");
        Directory.CreateDirectory(uploadDir);

        string safeFileName = $"{Guid.NewGuid():N}{ext}";
        string fullPath = Path.Combine(uploadDir, safeFileName);

        await using var stream = File.Create(fullPath);
        await file.CopyToAsync(stream, cancellationToken);

        return Results.Ok(new RecipeImageUploadResultDto($"/uploads/recipes/{safeFileName}"));
    }

    private static async Task<IResult> AddMissingToShoppingListAsync(
        Guid id,
        CookRecipeRequestDto request,
        IRecipeService recipeSrv,
        CancellationToken cancellationToken)
    {
        int count = await recipeSrv.AddMissingIngredientsToShoppingListAsync(id, request.Servings, cancellationToken);
        return Results.Ok(count);
    }

    private static async Task<IResult> ImportFromUrlAsync(
        ImportRecipeUrlRequestDto request,
        IRecipeImportService importSrv,
        CancellationToken cancellationToken)
    {
        var dto = await importSrv.ImportFromUrlAsync(request.Url, cancellationToken);
        return Results.Ok(dto);
    }

    private static async Task<IResult> ImportFromHtmlAsync(
        ImportRecipeHtmlRequestDto request,
        IRecipeImportService importSrv,
        CancellationToken cancellationToken)
    {
        var dto = await importSrv.ImportFromHtmlAsync(request.Html, request.SourceUrl, cancellationToken);
        return Results.Ok(dto);
    }
}

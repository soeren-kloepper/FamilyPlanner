using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Infrastructure.External.Gemini;
using FamilyPlanner.Infrastructure.External.GoogleCalendar;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyPlanner.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string connectionString = configuration.GetConnectionString("DefaultConnection") ?? "Data Source=FamilyPlanner.db";

        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseSqlite(connectionString);
        });

        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());

        // Google Calendar Config & Client
        services.Configure<GoogleCalendarConfig>(configuration.GetSection(GoogleCalendarConfig.SectionName));
        services.AddHttpClient<IGoogleCalendarClient, GoogleCalendarClient>();

        // Google Gemini LLM Config & Recipe Extractor
        services.Configure<GeminiConfig>(configuration.GetSection(GeminiConfig.SectionName));
        services.AddHttpClient<GeminiRecipeExtractor>();
        services.AddScoped<IRecipeExtractor>(provider => provider.GetRequiredService<GeminiRecipeExtractor>());
        services.AddHttpClient<IGeminiOfferSearchClient, GeminiOfferSearchClient>(client =>
        {
            client.Timeout = TimeSpan.FromMinutes(3);
        });

        return services;
    }
}

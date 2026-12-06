using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Application.Services;

public interface IPantryService
{
    Task<List<PantryItemDto>> GetAllAsync(
        string? category = null,
        StorageLocation? location = null,
        bool? lowStockOnly = null,
        CancellationToken cancellationToken = default);

    Task<List<PantryItemDto>> GetPendingPutAwayAsync(CancellationToken cancellationToken = default);

    Task<PantryItemDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PantryItemDto> CreateAsync(CreatePantryItemDto dto, CancellationToken cancellationToken = default);

    Task<PantryItemDto?> UpdateAsync(Guid id, UpdatePantryItemDto dto, CancellationToken cancellationToken = default);

    Task<PantryItemDto?> PutAwayAsync(Guid id, PutAwayPantryItemDto dto, CancellationToken cancellationToken = default);

    Task<List<PantryItemDto>> PutAwayBatchAsync(List<PutAwayBatchItemDto> items, CancellationToken cancellationToken = default);

    Task<PantryItemDto?> AdjustStockAsync(Guid id, decimal amount, CancellationToken cancellationToken = default);

    Task<PantryItemDto?> ClearReservationAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Zieht die im Rezept angegebenen Zutaten aus dem Vorratsbestand ab.
    /// Gibt zurück, ob alle Zutaten ausreichend vorhanden waren bzw. welche gefehlt haben.
    /// </summary>
    Task<List<string>> DeductIngredientsAsync(
        List<RecipeIngredientDto> ingredients,
        decimal servingsRatio = 1.0m,
        CancellationToken cancellationToken = default);
}

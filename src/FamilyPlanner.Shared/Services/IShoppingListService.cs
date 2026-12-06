using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IShoppingListService
{
    Task<List<ShoppingListItemDto>> GetAllAsync(bool? purchasedFilter = null, CancellationToken cancellationToken = default);

    Task<ShoppingListItemDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ShoppingListItemDto> CreateAsync(CreateShoppingListItemDto dto, CancellationToken cancellationToken = default);

    Task<ShoppingListItemDto?> UpdateAsync(Guid id, UpdateShoppingListItemDto dto, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Markiert einen Artikel als gekauft/nicht gekauft.
    /// Beim Kauf wird der Artikel automatisch in die Vorratskammer übernommen.
    /// </summary>
    Task<ShoppingListItemDto?> SetPurchasedStatusAsync(Guid id, bool isPurchased, CancellationToken cancellationToken = default);

    Task<int> ClearPurchasedItemsAsync(CancellationToken cancellationToken = default);

    Task<CheckOffersResultDto> CheckOffersAsync(CancellationToken cancellationToken = default);
}

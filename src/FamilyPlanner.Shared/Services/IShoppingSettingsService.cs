using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IShoppingSettingsService
{
    Task<List<ShoppingCategoryDto>> GetCategoriesAsync(CancellationToken cancellationToken = default);

    Task<ShoppingCategoryDto> CreateCategoryAsync(string name, CancellationToken cancellationToken = default);

    Task<ShoppingCategoryDto?> UpdateCategoryAsync(Guid id, string name, CancellationToken cancellationToken = default);

    Task<bool> DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default);

    Task<List<SupermarketDto>> GetSupermarketsAsync(CancellationToken cancellationToken = default);

    Task<SupermarketDto> CreateSupermarketAsync(string name, CancellationToken cancellationToken = default);

    Task<bool> DeleteSupermarketAsync(Guid id, CancellationToken cancellationToken = default);

    Task<SupermarketDto?> UpdateSupermarketCategoryOrderAsync(Guid supermarketId, List<Guid> orderedCategoryIds, CancellationToken cancellationToken = default);
}

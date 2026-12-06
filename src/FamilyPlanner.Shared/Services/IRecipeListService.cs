using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IRecipeListService
{
    Task<List<RecipeListDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<RecipeListDto> CreateAsync(CreateRecipeListDto dto, CancellationToken cancellationToken = default);

    Task<RecipeListDto?> UpdateAsync(Guid id, UpdateRecipeListDto dto, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> AddRecipeToListAsync(Guid listId, Guid recipeId, CancellationToken cancellationToken = default);

    Task<bool> RemoveRecipeFromListAsync(Guid listId, Guid recipeId, CancellationToken cancellationToken = default);
}

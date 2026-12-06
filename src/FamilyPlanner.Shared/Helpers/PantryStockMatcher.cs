using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Shared.Helpers;

public enum PantryMatchState
{
    Missing = 0,
    Partial = 1,
    Sufficient = 2
}

public sealed record IngredientStockStatus(
    PantryMatchState State,
    decimal AvailableQuantity,
    string Unit
);

/// <summary>
/// Hilfsklasse zum Abgleich benötigter Rezeptzutaten mit dem aktuellen freien Vorratsbestand.
/// </summary>
public static class PantryStockMatcher
{
    public static IngredientStockStatus EvaluateIngredient(
        string ingredientName,
        decimal neededQuantity,
        string unit,
        IReadOnlyList<PantryItemDto> pantryItems)
    {
        if (string.IsNullOrWhiteSpace(ingredientName) || pantryItems.Count == 0)
        {
            return new IngredientStockStatus(PantryMatchState.Missing, 0m, unit);
        }

        string trimmedName = ingredientName.Trim();
        string targetUnit = string.IsNullOrWhiteSpace(unit) ? "Stk" : unit.Trim();

        decimal totalAvailable = 0m;
        foreach (var item in pantryItems)
        {
            if (item.IsPendingPutAway ||
                !string.Equals(item.Name.Trim(), trimmedName, StringComparison.OrdinalIgnoreCase) ||
                !UnitConverter.AreCompatible(item.Unit, targetUnit))
            {
                continue;
            }

            decimal free = Math.Max(0m, item.Quantity - item.ReservedQuantity);
            if (free <= 0m)
            {
                continue;
            }

            totalAvailable += UnitConverter.ConvertUnit(free, item.Unit, targetUnit);
        }

        totalAvailable = Math.Round(totalAvailable, 2);
        if (totalAvailable <= 0m)
        {
            return new IngredientStockStatus(PantryMatchState.Missing, 0m, targetUnit);
        }

        PantryMatchState state = totalAvailable >= neededQuantity
            ? PantryMatchState.Sufficient
            : PantryMatchState.Partial;

        return new IngredientStockStatus(state, totalAvailable, targetUnit);
    }

    public static bool HasAllIngredientsInStock(RecipeDto recipe, IReadOnlyList<PantryItemDto> pantryItems)
    {
        List<(string Name, decimal Quantity, string Unit, bool IsOptional)> allIngredients = recipe.Ingredients
            .Select(i => (i.Name, i.Quantity, i.Unit, i.IsOptional))
            .ToList();

        if (recipe.LinkedRecipes is { Count: > 0 })
        {
            foreach (var linked in recipe.LinkedRecipes)
            {
                decimal ratio = linked.Servings > 0 && recipe.Servings > 0
                    ? (decimal)recipe.Servings / linked.Servings
                    : 1m;

                foreach (var ing in linked.Ingredients)
                {
                    allIngredients.Add((ing.Name, ing.Quantity * ratio, ing.Unit, ing.IsOptional));
                }
            }
        }

        var required = allIngredients.Where(i => !i.IsOptional && !string.IsNullOrWhiteSpace(i.Name)).ToList();
        if (required.Count == 0)
        {
            return false;
        }

        // Gleiche Zutaten über Gruppen/Teilrezepte hinweg aufsummieren
        Dictionary<string, (string Name, decimal Needed, string Unit)> grouped = new(StringComparer.OrdinalIgnoreCase);
        foreach (var ing in required)
        {
            string key = ing.Name.Trim();
            if (grouped.TryGetValue(key, out var existing))
            {
                if (UnitConverter.AreCompatible(existing.Unit, ing.Unit))
                {
                    var (sumQty, sumUnit) = UnitConverter.AddQuantities(existing.Needed, existing.Unit, ing.Quantity, ing.Unit);
                    grouped[key] = (existing.Name, sumQty, sumUnit);
                }
                else
                {
                    // Bei inkompatiblen Einheiten separat prüfen
                    if (EvaluateIngredient(ing.Name, ing.Quantity, ing.Unit, pantryItems).State != PantryMatchState.Sufficient)
                    {
                        return false;
                    }
                }
            }
            else
            {
                grouped[key] = (key, ing.Quantity, ing.Unit);
            }
        }

        foreach (var entry in grouped.Values)
        {
            if (EvaluateIngredient(entry.Name, entry.Needed, entry.Unit, pantryItems).State != PantryMatchState.Sufficient)
            {
                return false;
            }
        }

        return true;
    }
}

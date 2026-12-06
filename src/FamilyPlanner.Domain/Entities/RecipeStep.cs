using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Strukturierter Zubereitungsschritt eines Rezepts (inkl. optionaler Gruppierung und Thermomix-Einstellungen).
/// </summary>
public sealed class RecipeStep : BaseEntity
{
    public Guid RecipeId { get; set; }

    public Recipe? Recipe { get; set; }

    public int StepNumber { get; set; } = 1;

    /// <summary>
    /// Optionale Gruppierung (z. B. "Für den Teig", "Für die Soße").
    /// </summary>
    public string GroupName { get; set; } = string.Empty;

    public string Instruction { get; set; } = string.Empty;

    /// <summary>
    /// Optionale Thermomix- / Cookidoo-Parameter (z. B. "10 Min. / 100°C / Linkslauf / Stufe 1").
    /// </summary>
    public string? ThermomixSettings { get; set; }
}

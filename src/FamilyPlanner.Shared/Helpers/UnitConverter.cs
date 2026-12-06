namespace FamilyPlanner.Shared.Helpers;

/// <summary>
/// Hilfsklasse zum Umrechnen und Zusammenführen kompatibler Einheiten (g/kg, ml/l).
/// </summary>
public static class UnitConverter
{
    public static bool AreCompatible(string unitA, string unitB)
    {
        string normA = NormalizeKey(unitA);
        string normB = NormalizeKey(unitB);

        if (normA == normB)
        {
            return true;
        }

        return (IsWeight(normA) && IsWeight(normB)) ||
               (IsVolume(normA) && IsVolume(normB));
    }

    public static bool TryConvertToBase(decimal quantity, string unit, out decimal baseQuantity, out string baseUnit)
    {
        string norm = NormalizeKey(unit);
        switch (norm)
        {
            case "g":
                baseQuantity = quantity;
                baseUnit = "g";
                return true;
            case "kg":
                baseQuantity = quantity * 1000m;
                baseUnit = "g";
                return true;
            case "ml":
                baseQuantity = quantity;
                baseUnit = "ml";
                return true;
            case "l":
                baseQuantity = quantity * 1000m;
                baseUnit = "ml";
                return true;
            default:
                baseQuantity = quantity;
                baseUnit = unit.Trim();
                return false;
        }
    }

    public static (decimal Quantity, string Unit) AddQuantities(
        decimal qtyA,
        string unitA,
        decimal qtyB,
        string unitB)
    {
        if (TryConvertToBase(qtyA, unitA, out decimal baseA, out string baseUnitA) &&
            TryConvertToBase(qtyB, unitB, out decimal baseB, out string baseUnitB) &&
            baseUnitA == baseUnitB)
        {
            return NormalizeDisplay(baseA + baseB, baseUnitA);
        }

        if (NormalizeKey(unitA) == NormalizeKey(unitB))
        {
            return (qtyA + qtyB, unitA.Trim());
        }

        return (qtyA, unitA.Trim());
    }

    public static (decimal Quantity, string Unit) SubtractQuantities(
        decimal stockQty,
        string stockUnit,
        decimal deductQty,
        string deductUnit)
    {
        if (TryConvertToBase(stockQty, stockUnit, out decimal baseStock, out string baseUnitStock) &&
            TryConvertToBase(deductQty, deductUnit, out decimal baseDeduct, out string baseUnitDeduct) &&
            baseUnitStock == baseUnitDeduct)
        {
            decimal remaining = Math.Max(0m, baseStock - baseDeduct);
            return NormalizeDisplay(remaining, baseUnitStock);
        }

        decimal simpleRemaining = Math.Max(0m, stockQty - deductQty);
        return (simpleRemaining, stockUnit.Trim());
    }

    public static (decimal Quantity, string Unit) NormalizeDisplay(decimal quantity, string unit)
    {
        if (!TryConvertToBase(quantity, unit, out decimal baseQty, out string baseUnit))
        {
            return (quantity, unit.Trim());
        }

        if (baseUnit == "g")
        {
            return baseQty >= 1000m
                ? (Math.Round(baseQty / 1000m, 3), "kg")
                : (Math.Round(baseQty, 2), "g");
        }

        if (baseUnit == "ml")
        {
            return baseQty >= 1000m
                ? (Math.Round(baseQty / 1000m, 3), "l")
                : (Math.Round(baseQty, 2), "ml");
        }

        return (quantity, unit.Trim());
    }

    public static decimal ConvertUnit(decimal quantity, string fromUnit, string toUnit)
    {
        if (NormalizeKey(fromUnit) == NormalizeKey(toUnit))
        {
            return quantity;
        }

        if (TryConvertToBase(quantity, fromUnit, out decimal baseQty, out string fromBase) &&
            TryConvertToBase(1m, toUnit, out decimal toFactor, out string toBase) &&
            fromBase == toBase &&
            toFactor > 0m)
        {
            return Math.Round(baseQty / toFactor, 3);
        }

        return quantity;
    }

    private static readonly Dictionary<string, (string Singular, string Plural)> GermanUnitForms =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["packung"] = ("Packung", "Packungen"),
            ["packungen"] = ("Packung", "Packungen"),
            ["päckchen"] = ("Päckchen", "Päckchen"),
            ["dose"] = ("Dose", "Dosen"),
            ["dosen"] = ("Dose", "Dosen"),
            ["flasche"] = ("Flasche", "Flaschen"),
            ["flaschen"] = ("Flasche", "Flaschen"),
            ["scheibe"] = ("Scheibe", "Scheiben"),
            ["scheiben"] = ("Scheibe", "Scheiben"),
            ["zehe"] = ("Zehe", "Zehen"),
            ["zehen"] = ("Zehe", "Zehen"),
            ["prise"] = ("Prise", "Prisen"),
            ["prisen"] = ("Prise", "Prisen"),
            ["tasse"] = ("Tasse", "Tassen"),
            ["tassen"] = ("Tasse", "Tassen"),
            ["kugel"] = ("Kugel", "Kugeln"),
            ["kugeln"] = ("Kugel", "Kugeln"),
            ["stange"] = ("Stange", "Stangen"),
            ["stangen"] = ("Stange", "Stangen"),
            ["knolle"] = ("Knolle", "Knollen"),
            ["knollen"] = ("Knolle", "Knollen"),
            ["glas"] = ("Glas", "Gläser"),
            ["gläser"] = ("Glas", "Gläser"),
            ["blatt"] = ("Blatt", "Blätter"),
            ["blätter"] = ("Blatt", "Blätter"),
            ["kopf"] = ("Kopf", "Köpfe"),
            ["köpfe"] = ("Kopf", "Köpfe"),
            ["sack"] = ("Sack", "Säcke"),
            ["säcke"] = ("Sack", "Säcke"),
            ["zweig"] = ("Zweig", "Zweige"),
            ["zweige"] = ("Zweig", "Zweige"),
            ["becher"] = ("Becher", "Becher"),
            ["würfel"] = ("Würfel", "Würfel"),
            ["bund"] = ("Bund", "Bund"),
            ["tropfen"] = ("Tropfen", "Tropfen")
        };

    public static string FormatQuantity(decimal quantity)
    {
        return quantity.ToString("0.####");
    }

    public static string FormatUnit(decimal quantity, string? unit)
    {
        if (string.IsNullOrWhiteSpace(unit))
        {
            return string.Empty;
        }

        string trimmed = unit.Trim();
        if (GermanUnitForms.TryGetValue(trimmed, out var forms))
        {
            return quantity == 1m ? forms.Singular : forms.Plural;
        }

        return trimmed;
    }

    public static string FormatQuantityWithUnit(decimal quantity, string? unit)
    {
        string qtyText = FormatQuantity(quantity);
        string unitText = FormatUnit(quantity, unit);
        return string.IsNullOrEmpty(unitText) ? qtyText : $"{qtyText} {unitText}";
    }

    public static string ToCanonicalSingular(string unit)
    {
        if (string.IsNullOrWhiteSpace(unit))
        {
            return "Stk";
        }

        string trimmed = unit.Trim();
        return GermanUnitForms.TryGetValue(trimmed, out var forms) ? forms.Singular : trimmed;
    }

    public static string NormalizeKey(string unit)
    {
        string trimmed = unit.Trim().ToLowerInvariant();
        if (GermanUnitForms.TryGetValue(trimmed, out var forms))
        {
            return forms.Singular.ToLowerInvariant();
        }

        return trimmed switch
        {
            "gramm" or "g" => "g",
            "kilogramm" or "kg" => "kg",
            "milliliter" or "ml" => "ml",
            "liter" or "l" => "l",
            "stück" or "stk" or "st" => "stk",
            _ => trimmed
        };
    }

    private static bool IsWeight(string normalizedUnit) => normalizedUnit is "g" or "kg";

    private static bool IsVolume(string normalizedUnit) => normalizedUnit is "ml" or "l";
}

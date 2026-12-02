using PriceHunt.Application.Abstractions;
using PriceHunt.Application.Common;
using PriceHunt.Application.Suppliers;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Application.Searching;

/// <summary>A validated, normalised search that is ready to run.</summary>
internal sealed record SearchPlan(
    string FromLocation,
    string ToLocation,
    DateOnly FromDate,
    DateOnly ToDate,
    IReadOnlyList<ISupplierClient> Suppliers);

/// <summary>
/// Turns raw <see cref="SearchCriteria"/> into a <see cref="SearchPlan"/>, or reports everything that is wrong with it.
/// The single place where search input is validated, whichever transport it came through.
/// </summary>
internal static class SearchPlanner
{
    public static SearchPlan Plan(SearchCriteria criteria, ISupplierRegistry registry)
    {
        var errors = new ValidationErrors();

        var fromLocation = ValidateLocation(criteria.FromLocation, "fromLocation", "From location", errors);
        var toLocation = ValidateLocation(criteria.ToLocation, "toLocation", "To location", errors);

        if (fromLocation.Length > 0 && string.Equals(fromLocation, toLocation, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("toLocation", "To location must differ from the from location.");
        }

        if (criteria.FromDate is null)
        {
            errors.Add("fromDate", "From date is required.");
        }

        if (criteria.ToDate is null)
        {
            errors.Add("toDate", "To date is required.");
        }

        if (criteria.FromDate > criteria.ToDate)
        {
            errors.Add("toDate", "To date must not be earlier than the from date.");
        }

        var suppliers = ResolveSuppliers(criteria.SupplierIds, registry, errors);

        errors.ThrowIfAny();

        return new SearchPlan(fromLocation, toLocation, criteria.FromDate!.Value, criteria.ToDate!.Value, suppliers);
    }

    private static string ValidateLocation(string? value, string field, string label, ValidationErrors errors)
    {
        var location = value?.Trim() ?? string.Empty;

        if (location.Length == 0)
        {
            errors.Add(field, $"{label} is required.");
        }
        else if (location.Length > Search.MaxLocationLength)
        {
            errors.Add(field, $"{label} must be at most {Search.MaxLocationLength} characters long.");
        }

        return location;
    }

    private static IReadOnlyList<ISupplierClient> ResolveSuppliers(
        IReadOnlyCollection<string>? supplierIds,
        ISupplierRegistry registry,
        ValidationErrors errors)
    {
        // No list at all means the default: every supplier.
        if (supplierIds is null)
        {
            return registry.Clients;
        }

        if (supplierIds.Count == 0)
        {
            errors.Add("supplierIds", "Select at least one supplier.");
            return [];
        }

        var selected = new List<ISupplierClient>(supplierIds.Count);
        var unknown = new List<string>();

        foreach (var supplierId in supplierIds.Distinct(StringComparer.Ordinal))
        {
            if (registry.TryGetClient(supplierId, out var client))
            {
                selected.Add(client);
            }
            else
            {
                unknown.Add(supplierId);
            }
        }

        if (unknown.Count > 0)
        {
            errors.Add("supplierIds", $"Unknown supplier(s): {string.Join(", ", unknown)}.");
        }

        return selected;
    }
}

using ServiceLib.Models.Dto;

namespace ServiceLib.Helper;

public static class TypeFilterHelper
{
    public static List<string> DistinctTypes(IEnumerable<ProfileItemModel> items)
    {
        return items
            .Select(t => t.ConfigType.ToString())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static bool Matches(string? configType, ISet<string> checkedTypes)
    {
        return checkedTypes.Count == 0
            || (!string.IsNullOrWhiteSpace(configType) && checkedTypes.Contains(configType));
    }
}

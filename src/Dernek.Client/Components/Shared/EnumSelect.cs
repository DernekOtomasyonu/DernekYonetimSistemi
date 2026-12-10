using Dernek.Common.Enums;

namespace Dernek.Client.Components.Shared;

/// <summary>Enum'lardan select/sikayet listesi uretir - tum formlarda tek yol.</summary>
public static class EnumSelect
{
    public static List<UiSelect.SelectItem> Of<T>() where T : struct, Enum
        => Enum.GetValues<T>().Select(v => new UiSelect.SelectItem(v.ToString(), DisplayNames.Of(v))).ToList();

    public static T Parse<T>(string? value) where T : struct, Enum
        => Enum.TryParse<T>(value, out var v) ? v : default;
}

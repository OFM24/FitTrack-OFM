namespace FitTrack.Domain.Common;

internal static class Text
{
    public static string Required(string? value, int max, string field)
    {
        value = value?.Trim() ?? "";
        if (value.Length == 0)
            throw new DomainException($"{field} es obligatorio.");
        return value.Length <= max ? value : throw new DomainException($"{field} admite hasta {max} caracteres.");
    }

    public static string? Optional(string? value, int max, string field) =>
        string.IsNullOrWhiteSpace(value) ? null : Required(value, max, field);
}

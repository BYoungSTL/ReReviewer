using System.ComponentModel.DataAnnotations;
using ReReviewer.Data.Entities.Enums;

namespace ReReviewer.Application.Services.Base;

internal static class InputValidation
{
    // Название на английском у знака и критерия: длина — как в базе.
    public const int MaxTitleEnLength = 250;

    private const int MaxMaterialTitleLength = 250;
    private const int MaxMaterialUrlLength = 800;

    public static string RequiredText(string? value, string fieldName) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ValidationException($"{fieldName} must not be empty.")
            : value.Trim();

    public static string? OptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string? OptionalText(string? value, int maxLength, string fieldName) =>
        OptionalText(value) is { } text ? MaxLength(text, maxLength, fieldName) : null;

    public static string MaxLength(string value, int maxLength, string fieldName) =>
        value.Length > maxLength
            ? throw new ValidationException($"{fieldName} must be at most {maxLength} characters long.")
            : value;

    // Только абсолютные адреса http и https: ссылки выводятся на сайте, javascript: и прочее туда не попадёт.
    public static string HttpUrl(string? value, int maxLength, string fieldName)
    {
        var url = MaxLength(RequiredText(value, fieldName), maxLength, fieldName);

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? url
            : throw new ValidationException($"{fieldName} must be an http or https address.");
    }

    // Материал, который предлагает пользователь (отдельной заявкой или в отзыве). Длины — как у Materials в базе.
    public static string MaterialTitle(string? value) =>
        MaxLength(RequiredText(value, "Material title"), MaxMaterialTitleLength, "Material title");

    public static string MaterialUrl(string? value) =>
        HttpUrl(value, MaxMaterialUrlLength, "Material link");

    public static MaterialFormat ParseMaterialFormat(string? format) =>
        Enum.TryParse<MaterialFormat>(format, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new ValidationException(
                $"Unknown material format '{format}'. Allowed: {string.Join(", ", Enum.GetNames<MaterialFormat>())}.");

    // Enum.TryParse принял бы и число ("0"), поэтому сравниваются имена.
    public static VoteType ParseVote(string? vote) =>
        Enum.GetNames<VoteType>().FirstOrDefault(name => string.Equals(name, vote, StringComparison.OrdinalIgnoreCase)) is { } name
            ? Enum.Parse<VoteType>(name)
            : throw new ValidationException($"Unknown vote '{vote}'. Allowed: {string.Join(", ", Enum.GetNames<VoteType>())}.");

    // Id из вложенных моделей (например, жанры игры): при сохранении он обязателен.
    public static List<TKey> RequiredIds<TItem, TKey>(IEnumerable<TItem> items, Func<TItem, TKey?> id, string itemName)
        where TKey : struct =>
        items
            .Select(item => id(item) ?? throw new ValidationException($"{itemName} id is required."))
            .ToList();
}
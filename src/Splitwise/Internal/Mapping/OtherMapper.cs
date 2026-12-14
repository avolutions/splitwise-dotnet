using Splitwise.Models;
using Dto = Splitwise.Generated;

namespace Splitwise.Internal.Mapping;

/// <summary>
/// Maps the generated currency and category DTOs to the public models.
/// </summary>
internal static class OtherMapper
{
    public static Currency ToModel(Dto.Currencies dto) => new()
    {
        CurrencyCode = dto.Currency_code ?? throw MappingErrors.Missing("currency", "currency_code"),
        Unit = dto.Unit ?? "",
    };

    public static Category ToModel(Dto.ParentCategory dto) =>
        ToModel(dto, dto.Subcategories?.Select(c => ToModel(c, [])).ToList() ?? []);

    private static Category ToModel(Dto.Category dto, IReadOnlyList<Category> subcategories) => new()
    {
        Id = dto.Id ?? throw MappingErrors.Missing("category", "id"),
        Name = dto.Name ?? "",
        Icon = UserMapper.ToUri(dto.Icon),
        IconTypes = dto.Icon_types is { } icons
            ? new CategoryIcons
            {
                SlimSmall = icons.Slim?.Small,
                SlimLarge = icons.Slim?.Large,
                SquareLarge = icons.Square?.Large,
                SquareXLarge = icons.Square?.Xlarge,
            }
            : null,
        Subcategories = subcategories,
    };
}

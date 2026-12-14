using Splitwise.Internal.Json;
using Splitwise.Models;
using Dto = Splitwise.Generated;

namespace Splitwise.Internal.Mapping;

/// <summary>
/// Maps the generated user DTOs to the public models, and public requests to DTOs.
/// </summary>
internal static class UserMapper
{
    public static User ToModel(Dto.User dto) => new()
    {
        Id = dto.Id ?? throw MappingErrors.Missing("user", "id"),
        FirstName = dto.First_name ?? "",
        LastName = dto.Last_name,
        Email = dto.Email,
        RegistrationStatus = ToRegistrationStatus(dto.Registration_status),
        Picture = ToModel(dto.Picture),
        CustomPicture = dto.Custom_picture ?? false,
    };

    public static CurrentUser ToModel(Dto.CurrentUser dto) => new()
    {
        Id = dto.Id ?? throw MappingErrors.Missing("user", "id"),
        FirstName = dto.First_name ?? "",
        LastName = dto.Last_name,
        Email = dto.Email,
        RegistrationStatus = ToRegistrationStatus(dto.Registration_status),
        Picture = ToModel(dto.Picture),
        CustomPicture = dto.Custom_picture ?? false,
        NotificationsRead = SplitwiseFormat.TryParseDateTime(dto.Notifications_read),
        NotificationsCount = dto.Notifications_count ?? 0,
        NotificationSettings = dto.Notifications is { } settings ? new Dictionary<string, bool>(settings) : new Dictionary<string, bool>(),
        DefaultCurrency = dto.Default_currency,
        Locale = dto.Locale,
    };

    public static Dto.UpdateUserRequest ToDto(UpdateUserRequest request) => new()
    {
        First_name = request.FirstName,
        Last_name = request.LastName,
        Email = request.Email,
        Password = request.Password,
        Locale = request.Locale,
        Default_currency = request.DefaultCurrency,
    };

    public static RegistrationStatus ToRegistrationStatus(string? value) => value switch
    {
        "confirmed" => RegistrationStatus.Confirmed,
        "dummy" => RegistrationStatus.Dummy,
        "invited" => RegistrationStatus.Invited,
        _ => RegistrationStatus.Unknown,
    };

    private static UserPicture? ToModel(Dto.Picture? dto) => dto is null
        ? null
        : new UserPicture { Small = ToUri(dto.Small), Medium = ToUri(dto.Medium), Large = ToUri(dto.Large) };

    private static Uri? ToUri(string? value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null;
}

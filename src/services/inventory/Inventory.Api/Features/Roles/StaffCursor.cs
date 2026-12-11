using System.Buffers.Text;
using System.Text.Json;
using BuildingBlocks.Core.Errors;

namespace Inventory.Api.Features.Roles;

internal sealed record StaffCursor(string? Email, Guid Id)
{
    public const string InvalidCode = "invalid-cursor";

    public string Encode() => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(this));

    public static StaffCursor? Decode(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            if (JsonSerializer.Deserialize<StaffCursor>(Base64Url.DecodeFromChars(value)) is { } cursor
                && cursor.Id != Guid.Empty
                && cursor.Email is not { Length: 0 })
            {
                return cursor;
            }
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
        }

        throw new DomainException(InvalidCode, DomainErrorKind.Rule, "The page token is invalid.");
    }
}

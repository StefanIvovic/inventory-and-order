using System.Buffers.Text;
using System.Text.Json;
using BuildingBlocks.Core.Errors;

namespace Inventory.Api.Features.Warehouses;

internal sealed record WarehouseCursor(string Code)
{
    public const string InvalidCode = "invalid-cursor";

    public string Encode() => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(this));

    public static WarehouseCursor? Decode(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            if (JsonSerializer.Deserialize<WarehouseCursor>(Base64Url.DecodeFromChars(value)) is { Code.Length: > 0 } cursor)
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

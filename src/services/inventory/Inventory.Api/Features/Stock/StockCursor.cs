using System.Buffers.Text;
using System.Text.Json;
using BuildingBlocks.Core.Errors;

namespace Inventory.Api.Features.Stock;

internal sealed record StockCursor(string Sku, string Warehouse)
{
    public const string InvalidCode = "invalid-cursor";

    public string Encode() => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(this));

    public static StockCursor? Decode(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            if (JsonSerializer.Deserialize<StockCursor>(Base64Url.DecodeFromChars(value)) is { Sku.Length: > 0, Warehouse.Length: > 0 } cursor)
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

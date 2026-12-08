using System.Buffers.Text;
using System.Text.Json;
using BuildingBlocks.Core.Errors;

namespace Inventory.Api.Features.Stock.ListStockEntries;

internal sealed record StockEntryCursor(long Sequence)
{
    public const string InvalidCode = "invalid-cursor";

    public string Encode() => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(this));

    public static StockEntryCursor? Decode(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            if (JsonSerializer.Deserialize<StockEntryCursor>(Base64Url.DecodeFromChars(value)) is { Sequence: > 0 } cursor)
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

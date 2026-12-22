using System.Globalization;

namespace Order.Api.Features.Orders.ListOrders;

internal sealed record OrderSearch(long? Number, string? EmailPrefix, bool MatchesNothing)
{
    public static OrderSearch? Parse(string? q)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return null;
        }

        var text = q.Trim();
        var digits = text.StartsWith('#') ? text[1..] : text;
        if (digits.Length > 0 && digits.All(char.IsAsciiDigit))
        {
            return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? new OrderSearch(number, null, false)
                : new OrderSearch(null, null, true);
        }

        return new OrderSearch(null, Persistence.LocalUser.Normalize(text), false);
    }
}

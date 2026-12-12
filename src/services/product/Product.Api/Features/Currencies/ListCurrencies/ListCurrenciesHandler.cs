using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Persistence;

namespace Product.Api.Features.Currencies.ListCurrencies;

public sealed class ListCurrenciesHandler(IRequestContext context, ProductDbContext db, ICommandValidation<ListCurrencies> validation)
    : CommandHandler<ProductDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1309", Justification = "Translated to a SQL comparison of fixed capital-letter codes.")]
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    public async Task<CurrencyList> Handle(ListCurrencies query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(ProductPermissions.ProductsView, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = CurrencyCursor.Decode(query.After);
        var canManage = await Permissions.HasAsync(ProductPermissions.SettingsManage, cancellationToken);

        var defaultCode = await Db.TenantSettings.Select(s => s.DefaultCurrency).SingleOrDefaultAsync(cancellationToken);
        var defaultCurrency = defaultCode is null
            ? null
            : await Db.TenantCurrencies.AsNoTracking()
                .Where(c => c.Code == defaultCode)
                .Select(c => new CurrencyName(c.Code, c.Name))
                .SingleOrDefaultAsync(cancellationToken);

        var currencies = Db.TenantCurrencies.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var text = query.Q.Trim();
            var prefix = text.ToUpperInvariant();
            var pattern = LikePrefix(text);
            currencies = currencies.Where(c => c.Code.StartsWith(prefix) || EF.Functions.ILike(c.Name, pattern, LikeEscape));
        }

        var total = query.IncludeTotal ? await currencies.CountAsync(cancellationToken) : (int?)null;

        if (after is not null)
        {
            var code = after.Code;
            currencies = currencies.Where(c => string.Compare(c.Code, code) > 0);
        }

        var rows = await currencies
            .OrderBy(c => c.Code)
            .Take(query.Size + 1)
            .Select(c => new { c.Code, c.Name, c.MinorUnits })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > query.Size;
        var page = hasMore ? rows[..query.Size] : rows;
        var codes = page.Select(c => c.Code).ToList();
        var used = await Db.Products.Where(p => codes.Contains(p.Currency)).Select(p => p.Currency).Distinct().ToListAsync(cancellationToken);

        var items = page.Select(c =>
        {
            var isDefault = c.Code == defaultCode;
            return new CurrencyItem(
                c.Code,
                c.Name,
                c.MinorUnits,
                isDefault,
                new CurrencyActions(canManage && !isDefault && !used.Contains(c.Code), canManage && !isDefault));
        }).ToList();
        var next = hasMore ? new CurrencyCursor(page[^1].Code).Encode() : null;

        return new CurrencyList(items, next, total, defaultCurrency, new CurrencyListActions(canManage));
    }

    private const string LikeEscape = "\\";

    private static string LikePrefix(string text) =>
        text.Replace(LikeEscape, LikeEscape + LikeEscape, StringComparison.Ordinal)
            .Replace("%", LikeEscape + "%", StringComparison.Ordinal)
            .Replace("_", LikeEscape + "_", StringComparison.Ordinal) + "%";
}

using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using BuildingBlocks.Core.Errors;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;
using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Products;

public sealed record ListProducts(string? Q = null, string Status = ListProducts.DefaultStatus, int Size = ListProducts.DefaultSize, string? After = null, bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
    public const string DefaultStatus = ProductStatuses.Active;
    public const string AllStatuses = "all";
}

public sealed class ListProductsValidator : CommandValidator<ListProducts>
{
    public ListProductsValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListProducts.MaxSize);
        RuleFor(x => x.Q).MaximumLength(CatalogProduct.NameMaxLength);
        RuleFor(x => x.Status).Must(s => s is ProductStatuses.Active or ProductStatuses.Archived or ListProducts.AllStatuses)
            .WithMessage("The status is active, archived or all.");
    }
}

internal sealed record ProductCursor(string Sku)
{
    public const string InvalidCode = "invalid-cursor";

    public string Encode() => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(this));

    public static ProductCursor? Decode(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            if (JsonSerializer.Deserialize<ProductCursor>(Base64Url.DecodeFromChars(value)) is { Sku.Length: > 0 } cursor)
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

public sealed class ListProductsHandler(IRequestContext context, ProductDbContext db, ICommandValidation<ListProducts> validation)
    : CommandHandler<ProductDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1309", Justification = "Translated to a SQL comparison in the column collation.")]
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    public async Task<ProductList> Handle(ListProducts query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(ProductPermissions.ProductsView, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = ProductCursor.Decode(query.After);
        var canManage = await Permissions.HasAsync(ProductPermissions.ProductsManage, cancellationToken);

        var products = Db.Products.AsNoTracking();
        if (query.Status != ListProducts.AllStatuses)
        {
            var statusId = query.Status == ProductStatuses.Active ? ProductStatuses.ActiveValue.Id : ProductStatuses.ArchivedValue.Id;
            products = products.Where(p => p.StatusId == statusId);
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var prefix = CatalogProduct.Normalize(query.Q);
            products = products.Where(p => p.NormalizedSku.StartsWith(prefix) || p.NormalizedName.StartsWith(prefix));
        }

        var total = query.IncludeTotal ? await products.CountAsync(cancellationToken) : (int?)null;

        if (after is not null)
        {
            var sku = after.Sku;
            products = products.Where(p => string.Compare(p.NormalizedSku, sku) > 0);
        }

        var rows = await products
            .OrderBy(p => p.NormalizedSku)
            .Take(query.Size + 1)
            .Select(p => new { p.Id, p.Sku, p.NormalizedSku, p.Name, p.Price, p.Currency, p.StatusId })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > query.Size;
        var page = hasMore ? rows[..query.Size] : rows;
        var items = page.Select(p =>
        {
            var isActive = p.StatusId == ProductStatuses.ActiveValue.Id;
            return new ProductItem(p.Id, p.Sku, p.Name, TenantCurrency.Trim(p.Price), p.Currency, ProductStatuses.CodeOf(p.StatusId), ProductActionRules.For(canManage, isActive));
        }).ToList();
        var next = hasMore ? new ProductCursor(page[^1].NormalizedSku).Encode() : null;

        return new ProductList(items, next, total, new ProductListActions(canManage));
    }
}

public sealed record GetProduct(Guid Id);

public sealed class GetProductHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<ProductDetail> Handle(GetProduct query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(ProductPermissions.ProductsView, cancellationToken);
        var product = await Db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == query.Id, cancellationToken)
            ?? throw ProductErrors.NotFound();
        var canManage = await Permissions.HasAsync(ProductPermissions.ProductsManage, cancellationToken);
        return new ProductDetail(
            product.Id, product.Sku, product.Name, product.Description, TenantCurrency.Trim(product.Price), product.Currency, product.Status,
            product.CreatedAt, product.UpdatedAt, ProductActionRules.For(canManage, product.IsActive));
    }
}

public static class ListProductsEndpoint
{
    [WolverineGet("/products")]
    public static Task<ProductList> List(
        IMessageBus bus,
        CancellationToken cancellationToken,
        string? q = null,
        string status = ListProducts.DefaultStatus,
        int size = ListProducts.DefaultSize,
        string? after = null,
        bool includeTotal = false) =>
        bus.InvokeAsync<ProductList>(new ListProducts(q, status, size, after, includeTotal), cancellationToken);

    [WolverineGet("/products/{id:guid}")]
    public static Task<ProductDetail> Get(Guid id, IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<ProductDetail>(new GetProduct(id), cancellationToken);
}

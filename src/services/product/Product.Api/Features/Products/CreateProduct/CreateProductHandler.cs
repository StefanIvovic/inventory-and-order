using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;
using Wolverine;

namespace Product.Api.Features.Products.CreateProduct;

public sealed class CreateProductHandler(IRequestContext context, ProductDbContext db, ICommandValidation<CreateProduct> validation)
    : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<(CreatedProduct, OutgoingMessages)> Handle(CreateProduct command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.ProductsManage, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        var normalized = CatalogProduct.Normalize(command.Sku);
        if (await Db.Products.AnyAsync(p => p.NormalizedSku == normalized, cancellationToken))
        {
            throw ProductErrors.SkuTakenError();
        }

        var currency = command.Currency
            ?? await ProductFieldRules.DefaultCurrencyAsync(Db, cancellationToken)
            ?? throw CurrencyErrors.UnavailableError();

        var product = CatalogProduct.Create(command.Sku, command.Name, command.Description, currency, command.Price, Clock.GetUtcNow());
        Db.Products.Add(product);
        return (new CreatedProduct(product.Id), [.. ProductEvents.Created(product, Tenant.TenantId!)]);
    }
}

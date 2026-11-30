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

public sealed record CreateProduct(string Sku, string Name, string? Description, decimal Price, string? Currency);

public sealed class CreateProductValidator : CommandValidator<CreateProduct>
{
    public CreateProductValidator(ProductDbContext db)
    {
        RuleFor(x => x.Sku).NotEmpty().Matches(ProductFieldRules.SkuPattern)
            .WithMessage("The SKU is 1 to 64 letters, digits, '.', '_' or '-'.");
        ProductFieldRules.Name(RuleFor(x => x.Name));
        ProductFieldRules.Description(RuleFor(x => x.Description));
        ProductFieldRules.Currency(RuleFor(x => x.Currency), db);
        ProductFieldRules.Price(RuleFor(x => x.Price), db, x => x.Currency);
    }
}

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

public static class CreateProductEndpoint
{
    [WolverinePost("/products")]
    public static async Task<IResult> Post(CreateProduct command, IMessageBus bus, CancellationToken cancellationToken)
    {
        var created = await bus.InvokeAsync<CreatedProduct>(command, cancellationToken);
        return Results.Created($"/products/{created.Id}", created);
    }
}

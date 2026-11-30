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

public sealed record UpdateProductBody(string Name, string? Description, decimal Price, string Currency, string? Sku);

public sealed record UpdateProduct(Guid Id, string Name, string? Description, decimal Price, string Currency, string? Sku);

public sealed record ArchiveProduct(Guid Id);

public sealed record RestoreProduct(Guid Id);

public sealed class UpdateProductValidator : CommandValidator<UpdateProduct>
{
    public UpdateProductValidator(ProductDbContext db)
    {
        ProductFieldRules.Name(RuleFor(x => x.Name));
        ProductFieldRules.Description(RuleFor(x => x.Description));
        RuleFor(x => x.Currency).NotEmpty();
        ProductFieldRules.Currency(RuleFor(x => (string?)x.Currency), db);
        ProductFieldRules.Price(RuleFor(x => x.Price), db, x => x.Currency);
    }
}

public sealed class UpdateProductHandler(IRequestContext context, ProductDbContext db, ICommandValidation<UpdateProduct> validation)
    : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(UpdateProduct command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.ProductsManage, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        var product = await Db.Products.SingleOrDefaultAsync(p => p.Id == command.Id, cancellationToken) ?? throw ProductErrors.NotFound();
        if (command.Sku is not null && command.Sku != product.Sku)
        {
            throw ProductErrors.SkuImmutable();
        }

        var changed = product.Edit(command.Name, command.Description, command.Currency, command.Price, Clock.GetUtcNow());
        return changed ? [.. ProductEvents.Updated(product, Tenant.TenantId!)] : [];
    }
}

public sealed class ArchiveProductHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(ArchiveProduct command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.ProductsManage, cancellationToken);
        var product = await Db.Products.SingleOrDefaultAsync(p => p.Id == command.Id, cancellationToken) ?? throw ProductErrors.NotFound();
        return product.Archive(Clock.GetUtcNow()) ? [.. ProductEvents.Archived(product, Tenant.TenantId!)] : [];
    }
}

public sealed class RestoreProductHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(RestoreProduct command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.ProductsManage, cancellationToken);
        var product = await Db.Products.SingleOrDefaultAsync(p => p.Id == command.Id, cancellationToken) ?? throw ProductErrors.NotFound();
        return product.Restore(Clock.GetUtcNow()) ? [.. ProductEvents.Restored(product, Tenant.TenantId!)] : [];
    }
}

public static class ChangeProductEndpoints
{
    [WolverinePut("/products/{id:guid}")]
    public static async Task<IResult> Update(Guid id, UpdateProductBody body, IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        await bus.InvokeAsync(new UpdateProduct(id, body.Name, body.Description, body.Price, body.Currency, body.Sku), cancellationToken);
        return Results.NoContent();
    }

    [WolverinePost("/products/{id:guid}/archive")]
    public static async Task<IResult> Archive(Guid id, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new ArchiveProduct(id), cancellationToken);
        return Results.NoContent();
    }

    [WolverinePost("/products/{id:guid}/restore")]
    public static async Task<IResult> Restore(Guid id, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new RestoreProduct(id), cancellationToken);
        return Results.NoContent();
    }
}

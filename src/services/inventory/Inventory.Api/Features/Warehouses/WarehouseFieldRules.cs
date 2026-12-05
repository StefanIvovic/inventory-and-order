using FluentValidation;
using Inventory.Api.Persistence;

namespace Inventory.Api.Features.Warehouses;

public static class WarehouseFieldRules
{
    public const string CodePattern = "^[A-Za-z0-9._-]{1,32}$";

    public static void Code<T>(IRuleBuilderInitial<T, string> rule) =>
        rule.NotEmpty().Matches(CodePattern)
            .WithMessage($"The code is 1 to {Warehouse.CodeMaxLength} letters, digits, '.', '_' or '-'.");

    public static void Name<T>(IRuleBuilderInitial<T, string> rule) =>
        rule.Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= Warehouse.NameMaxLength)
            .WithMessage($"The name is required and at most {Warehouse.NameMaxLength} characters.");

    public static void Address<T>(IRuleBuilderInitial<T, string> rule) =>
        rule.Must(address => !string.IsNullOrWhiteSpace(address) && address.Trim().Length <= Warehouse.AddressMaxLength)
            .WithMessage($"The address is required and at most {Warehouse.AddressMaxLength} characters.");
}

using AutoMapper;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.Application.Features.Product.Create;

/// <summary>
/// AutoMapper profile for the Create Product vertical slice.
///
/// <para>
/// <strong>Registered mappings:</strong>
/// <list type="bullet">
///   <item>
///     <term><see cref="CreateProductRequest"/> → <see cref="CreateProductCommand"/></term>
///     <description>
///     Flat 1-to-1 by convention — all property names match. Used by the API controller
///     to translate the HTTP input into the MediatR command without manual construction.
///     </description>
///   </item>
///   <item>
///     <term><see cref="CreateProductCommand"/> → <see cref="Domain.Entities.Product"/></term>
///     <description>
///     Delegated to <see cref="CreateProductTypeConverter"/> which is resolved from the
///     DI container so that <see cref="ICurrentUser"/> and <see cref="IDateTime"/> can
///     be injected. The converter builds all value objects (Sku, Money, Barcode) and
///     calls the domain constructor with the correct audit arguments.
///     </description>
///   </item>
/// </list>
/// </para>
///
/// <para>
/// Discovered automatically by the assembly-scan in <c>DependencyInjection.AddApplication()</c>.
/// </para>
/// </summary>
public sealed class CreateProductMappingProfile : Profile
{
    public CreateProductMappingProfile()
    {
        // 1-to-1 by convention; no ForMember overrides required.
        CreateMap<CreateProductRequest, CreateProductCommand>();

        // Type converter handles value-object construction and audit injection.
        CreateMap<CreateProductCommand, Domain.Entities.Product>()
            .ConvertUsing<CreateProductTypeConverter>();
    }
}

/// <summary>
/// DI-resolved type converter that constructs a <see cref="Domain.Entities.Product"/>
/// aggregate from a <see cref="CreateProductCommand"/>.
///
/// <para>
/// <see cref="Domain.Entities.Product"/> exposes only private setters and requires:
/// <list type="bullet">
///   <item>Value objects — built by <see cref="Sku.Of"/>, <see cref="Money.Of"/>,
///         <see cref="Barcode.Of"/>.</item>
///   <item>Infrastructure arguments — <c>createdBy</c> from <see cref="ICurrentUser"/>
///         and <c>timestamp</c> from <see cref="IDateTime"/>.</item>
/// </list>
/// These cannot be derived from the source record alone, so AutoMapper resolves
/// this converter from the DI container and injects them normally.
/// </para>
///
/// <para>
/// <see cref="IAuthorizedRequest"/> on <see cref="CreateProductCommand"/> guarantees
/// that <c>AuthorizationBehavior</c> has already verified a valid identity before this
/// converter executes, so <c>ICurrentUser.UserId!.Value</c> is safe to unwrap.
/// </para>
/// </summary>
public sealed class CreateProductTypeConverter
    : ITypeConverter<CreateProductCommand, Domain.Entities.Product>
{
    private readonly ICurrentUser _currentUser;
    private readonly IDateTime    _dateTime;

    public CreateProductTypeConverter(ICurrentUser currentUser, IDateTime dateTime)
    {
        _currentUser = currentUser;
        _dateTime    = dateTime;
    }

    /// <inheritdoc/>
    public Domain.Entities.Product Convert(
        CreateProductCommand          source,
        Domain.Entities.Product       destination,
        ResolutionContext              context)
    {
        var sku       = Sku.Of(source.Sku);
        var price     = Money.Of(source.Price);
        var costPrice = source.CostPrice.HasValue ? Money.Of(source.CostPrice.Value) : null;
        var barcode   = source.Barcode is not null ? Barcode.Of(source.Barcode) : null;

        return new Domain.Entities.Product(
            source.Name,
            source.Description,
            sku,
            barcode,
            price,
            costPrice,
            source.InitialStock,
            source.LowStockThreshold,
            source.CategoryId,
            source.SupplierId,
            _currentUser.UserId!.Value,
            _dateTime.UtcNow);
    }
}

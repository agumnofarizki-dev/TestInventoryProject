using AutoMapper;

namespace InventoryManagement.Application.Mappings;

/// <summary>
/// Opt-in convention for DTOs that know how to configure their own mapping.
///
/// A DTO that implements <c>IMapFrom&lt;TSource&gt;</c> can override
/// <see cref="Mapping"/> to add custom member mappings, value converters,
/// or projection expressions — keeping the mapping logic co-located with
/// the DTO that uses it instead of scattered across profiles.
///
/// For DTOs with no custom mapping needs (all property names match),
/// implementing this interface with the default <see cref="Mapping"/>
/// is enough — AutoMapper's convention will handle the rest.
///
/// Usage:
/// <code>
/// public sealed class CategoryDto : IMapFrom&lt;Category&gt;
/// {
///     public Guid Id { get; init; }
///     public string Name { get; init; } = string.Empty;
///
///     // Override only when custom member configuration is needed.
///     public void Mapping(Profile profile) =>
///         profile.CreateMap&lt;Category, CategoryDto&gt;()
///             .ForMember(d => d.Name, opt => opt.MapFrom(s => s.Name.ToUpperInvariant()));
/// }
/// </code>
///
/// The <see cref="MappingProfile"/> scans this assembly for all types
/// implementing <c>IMapFrom&lt;T&gt;</c> and calls <see cref="Mapping"/>
/// on each at startup.
/// </summary>
public interface IMapFrom<T>
{
    void Mapping(Profile profile) => profile.CreateMap(typeof(T), GetType());
}

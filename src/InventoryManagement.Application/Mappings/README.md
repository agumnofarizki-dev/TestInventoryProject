# Mappings

AutoMapper profiles and the `IMapFrom<T>` convention that lets DTOs
self-describe their mapping configuration.

## How the convention works

1. A DTO implements `IMapFrom<TSource>`.
2. `MappingProfile` scans the assembly at startup and calls `Mapping(profile)`
   on each type.
3. The default `Mapping` implementation calls
   `profile.CreateMap(typeof(TSource), GetType())`.
4. To customise, override `Mapping` and call
   `profile.CreateMap<TSource, TDto>().ForMember(...)`.

## Example

```csharp
public sealed record CategoryDto : IMapFrom<Category>
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    // Default Mapping() — no override needed for flat name-matched properties.
}
```

## Files

| File | Purpose |
|------|---------|
| `IMapFrom.cs` | Opt-in mapping convention interface |
| `MappingProfile.cs` | Assembly-scanning AutoMapper profile |

## Conventions

- DTOs that are completely flat and name-matched use the default `Mapping()`.
- DTOs with complex projections, value object unwrapping, or computed properties
  override `Mapping()` directly on the DTO class.
- Never split a DTO's mapping across multiple profiles — keep the map with the DTO.

## What does NOT belong here

- DTO definitions → `DTOs/`
- Request/response contracts used externally → `Contracts/`

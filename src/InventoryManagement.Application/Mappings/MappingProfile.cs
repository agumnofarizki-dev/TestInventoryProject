using AutoMapper;

namespace InventoryManagement.Application.Mappings;

/// <summary>
/// AutoMapper profile that auto-discovers all DTOs implementing
/// <see cref="IMapFrom{T}"/> in this assembly and calls their
/// <c>Mapping</c> method to register the map.
///
/// Registered via <c>services.AddAutoMapper(typeof(MappingProfile).Assembly)</c>
/// in <c>DependencyInjection.AddApplication()</c>.
///
/// Extending mappings: implement <see cref="IMapFrom{T}"/> on any DTO.
/// No changes to this file are ever required when new DTOs are added.
/// </summary>
public sealed class MappingProfile : Profile
{
    public MappingProfile()
    {
        ApplyMappingsFromAssembly(typeof(MappingProfile).Assembly);
    }

    private void ApplyMappingsFromAssembly(System.Reflection.Assembly assembly)
    {
        var mapFromType = typeof(IMapFrom<>);

        var mappingMethodName = nameof(IMapFrom<object>.Mapping);

        bool HasInterface(Type t) =>
            t.IsGenericType && t.GetGenericTypeDefinition() == mapFromType;

        var types = assembly.GetExportedTypes()
            .Where(t => t.GetInterfaces().Any(HasInterface))
            .ToList();

        var argumentTypes = new[] { typeof(Profile) };

        foreach (var type in types)
        {
            var instance = Activator.CreateInstance(type);

            var methodInfo = type.GetMethod(mappingMethodName);

            if (methodInfo is not null)
            {
                methodInfo.Invoke(instance, new object[] { this });
                continue;
            }

            // No override — use the default interface implementation.
            var interfaces = type.GetInterfaces().Where(HasInterface);

            foreach (var iface in interfaces)
            {
                var ifaceMethod = iface.GetMethod(mappingMethodName, argumentTypes);
                ifaceMethod?.Invoke(instance, new object[] { this });
            }
        }
    }
}

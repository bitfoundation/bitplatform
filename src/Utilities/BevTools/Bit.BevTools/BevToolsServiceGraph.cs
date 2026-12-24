using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.BevTools;

/// <summary>
/// Static view of the DI container built from the <see cref="IServiceCollection"/> captured at registration time.
/// It shows what is registered and what implementation constructors ask for; it cannot observe runtime resolutions.
/// Instances and factory closures are never inspected, so configuration values and secrets are not exposed.
/// </summary>
public sealed class BevToolsServiceGraph
{
    private readonly Lazy<BevToolsDiagnostic[]> _findings;

    private BevToolsServiceGraph(List<BevToolsServiceInfo> services)
    {
        Services = services;
        _findings = new Lazy<BevToolsDiagnostic[]>(() => ComputeFindings().ToArray(), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public IReadOnlyList<BevToolsServiceInfo> Services { get; }

    public int Count => Services.Count;

    /// <summary>The findings of <see cref="Analyze"/>, computed once: the graph is immutable, and the Services panel reads them on every refresh.</summary>
    public IReadOnlyList<BevToolsDiagnostic> Findings => _findings.Value;

    public static BevToolsServiceGraph Build(IServiceCollection collection)
    {
        var services = new List<BevToolsServiceInfo>();
        var index = 0;
        foreach (var descriptor in collection)
        {
            Type? implementationType = null;
            string kind;
            var isGeneratedFactory = false;
            if (descriptor.IsKeyedService)
            {
                implementationType = descriptor.KeyedImplementationType;
                kind = descriptor.KeyedImplementationInstance is not null ? "Instance" : descriptor.KeyedImplementationFactory is not null ? "Factory" : "Type";
            }
            else
            {
                implementationType = descriptor.ImplementationType;
                kind = descriptor.ImplementationInstance is not null ? "Instance" : descriptor.ImplementationFactory is not null ? "Factory" : "Type";

                if (kind == "Factory" && BevToolsGeneratedServiceFactory.ImplementationOf(descriptor.ImplementationFactory) is { } generated)
                {
                    implementationType = generated;
                    isGeneratedFactory = true;
                }
            }

            if (kind == "Instance")
            {
                implementationType = descriptor.IsKeyedService ? descriptor.KeyedImplementationInstance?.GetType() : descriptor.ImplementationInstance?.GetType();
            }

            var serviceType = descriptor.ServiceType;
            var ns = serviceType.Namespace ?? "";
            services.Add(new BevToolsServiceInfo
            {
                Index = index++,
                ServiceType = serviceType,
                ServiceTypeName = BevToolsTypeNames.Short(serviceType),
                Lifetime = descriptor.Lifetime,
                ImplementationType = implementationType,
                ImplementationName = implementationType is null ? kind.ToLowerInvariant() : BevToolsTypeNames.Short(implementationType) + (kind == "Type" ? "" : isGeneratedFactory ? " (generated factory)" : " (" + kind.ToLowerInvariant() + ")"),
                RegistrationKind = kind,
                IsGeneratedFactory = isGeneratedFactory,
                IsKeyed = descriptor.IsKeyedService,
                Namespace = ns,
                IsFramework = ns.StartsWith("Microsoft.", StringComparison.Ordinal) || ns.StartsWith("System.", StringComparison.Ordinal),
            });
        }

        var byType = new Dictionary<Type, BevToolsServiceInfo>();
        var allByType = new Dictionary<Type, List<BevToolsServiceInfo>>();
        foreach (var service in services)
        {
            if (service.IsKeyed)
            {
                continue;
            }

            if (byType.TryGetValue(service.ServiceType, out var previous))
            {
                previous.IsShadowed = true;
            }

            byType[service.ServiceType] = service;

            if (allByType.TryGetValue(service.ServiceType, out var all) is false)
            {
                allByType[service.ServiceType] = all = [];
            }

            all.Add(service);
        }

        foreach (var service in services)
        {
            if (service.HasInspectableConstructor is false || service.ImplementationType is null || service.IsKeyed)
            {
                continue;
            }

            var ctor = PickConstructor(service.ImplementationType, byType, allByType);
            if (ctor is null)
            {
                continue;
            }

            // A keyed parameter's service is told apart by its key, which the graph has no edge for: linked by its type
            // alone it would name an unkeyed registration the container never hands it, and a finding on that would be false.
            if (ctor.GetParameters().Any(p => p.IsDefined(typeof(FromKeyedServicesAttribute), true)))
            {
                service.HasKeyedConstructorParameters = true;
                continue;
            }

            foreach (var parameter in ctor.GetParameters())
            {
                var dependencies = Resolve(parameter.ParameterType, byType, allByType);
                if (dependencies is null)
                {
                    if (!parameter.HasDefaultValue && !IsWellKnown(parameter.ParameterType))
                    {
                        service.UnresolvedDependencies.Add(BevToolsTypeNames.Short(parameter.ParameterType));
                    }

                    continue;
                }

                service.DependencyParameterCount++;
                foreach (var dependency in dependencies)
                {
                    service.Dependencies.Add(dependency);
                    dependency.Consumers.Add(service);
                }
            }
        }

        foreach (var service in services)
        {
            service.SubtreeSize = CountSubtree(service, new HashSet<BevToolsServiceInfo>());
        }

        return new BevToolsServiceGraph(services);
    }

    /// <summary>
    /// Picks the constructor the container would pick: the greediest one whose parameters can all be satisfied.
    /// Choosing the greediest constructor outright produced dependency edges that never exist at runtime, and those
    /// edges fed an <c>Error</c>-severity captive-dependency finding — a false alarm is worse than a missing one.
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "The type is a ServiceDescriptor's ImplementationType, whose public constructors trimming keeps, or the type a generated factory constructs, whose one public constructor that factory calls.")]
    private static ConstructorInfo? PickConstructor(Type type, Dictionary<Type, BevToolsServiceInfo> byType, Dictionary<Type, List<BevToolsServiceInfo>> allByType)
    {
        if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition)
        {
            return null;
        }

        var ctors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
        var marked = ctors.FirstOrDefault(c => c.IsDefined(typeof(ActivatorUtilitiesConstructorAttribute), false));
        if (marked is not null)
        {
            return marked;
        }

        ConstructorInfo? best = null;
        foreach (var ctor in ctors.OrderByDescending(c => c.GetParameters().Length))
        {
            best ??= ctor;
            if (ctor.GetParameters().All(p => p.HasDefaultValue || IsWellKnown(p.ParameterType) || Resolve(p.ParameterType, byType, allByType) is not null))
            {
                return ctor;
            }
        }

        return best;
    }

    /// <summary>
    /// The registrations the container hands a parameter of this type, or null when it has none to hand. An
    /// <see cref="IEnumerable{T}"/> the container makes itself gets every unkeyed registration of <c>T</c>, the closed ones
    /// and those of its open generic definition, and is empty rather than missing when there are none: linking it to the
    /// last registration alone hid a scoped item behind a singleton one, and the captive dependency it is with it.
    /// </summary>
    private static IReadOnlyList<BevToolsServiceInfo>? Resolve(Type parameterType, Dictionary<Type, BevToolsServiceInfo> byType, Dictionary<Type, List<BevToolsServiceInfo>> allByType)
    {
        if (byType.TryGetValue(parameterType, out var direct))
        {
            return [direct];
        }

        if (parameterType.IsConstructedGenericType && parameterType.GetGenericTypeDefinition() == typeof(IEnumerable<>))
        {
            var item = parameterType.GetGenericArguments()[0];
            var items = new List<BevToolsServiceInfo>();
            if (allByType.TryGetValue(item, out var closed))
            {
                items.AddRange(closed);
            }

            if (item.IsConstructedGenericType && allByType.TryGetValue(item.GetGenericTypeDefinition(), out var open))
            {
                items.AddRange(open);
            }

            return items;
        }

        return ResolveOne(parameterType, byType) is { } single ? [single] : null;
    }

    private static BevToolsServiceInfo? ResolveOne(Type parameterType, Dictionary<Type, BevToolsServiceInfo> byType)
    {
        if (byType.TryGetValue(parameterType, out var direct))
        {
            return direct;
        }

        if (parameterType.IsGenericType)
        {
            // Lazy<T> and IOptions<T> too, which resolve only through an open generic registration
            if (byType.TryGetValue(parameterType.GetGenericTypeDefinition(), out var openGeneric))
            {
                return openGeneric;
            }
        }

        return null;
    }

    private static bool IsWellKnown(Type type) =>
        type == typeof(IServiceProvider) || type == typeof(string) || type.IsPrimitive || type.IsValueType
        || type.Namespace?.StartsWith("Microsoft.Extensions.Logging", StringComparison.Ordinal) == true
        || type.Namespace?.StartsWith("Microsoft.Extensions.Options", StringComparison.Ordinal) == true;

    private static int CountSubtree(BevToolsServiceInfo service, HashSet<BevToolsServiceInfo> visited)
    {
        if (!visited.Add(service))
        {
            return 0;
        }

        var count = 0;
        foreach (var dependency in service.Dependencies)
        {
            count += 1 + CountSubtree(dependency, visited);
        }

        return count;
    }

    /// <summary>Returns the dependency cycles found through constructor parameters.</summary>
    public IReadOnlyList<IReadOnlyList<BevToolsServiceInfo>> FindCycles()
    {
        var cycles = new List<IReadOnlyList<BevToolsServiceInfo>>();
        var seenCycleKeys = new HashSet<string>();
        var state = new Dictionary<BevToolsServiceInfo, int>();
        var stack = new List<BevToolsServiceInfo>();

        foreach (var service in Services)
        {
            Visit(service);
        }

        return cycles;

        void Visit(BevToolsServiceInfo service)
        {
            if (state.TryGetValue(service, out var s))
            {
                if (s == 1)
                {
                    var start = stack.IndexOf(service);
                    if (start >= 0)
                    {
                        var cycle = stack.Skip(start).ToList();
                        var key = string.Join(">", cycle.Select(c => c.Index).Order());
                        if (seenCycleKeys.Add(key))
                        {
                            cycles.Add(cycle);
                        }
                    }
                }

                return;
            }

            state[service] = 1;
            stack.Add(service);
            foreach (var dependency in service.Dependencies)
            {
                Visit(dependency);
            }

            stack.RemoveAt(stack.Count - 1);
            state[service] = 2;
        }
    }

    /// <summary>Evidence-based findings about registrations: captive dependencies, cycles, unusually large graphs, shadowed registrations.</summary>
    public IEnumerable<BevToolsDiagnostic> Analyze() => Findings;

    private IEnumerable<BevToolsDiagnostic> ComputeFindings()
    {
        foreach (var service in Services)
        {
            if (service.IsShadowed || service.IsFramework)
            {
                continue;
            }

            foreach (var dependency in service.Dependencies)
            {
                if (service.Lifetime == ServiceLifetime.Singleton && dependency.Lifetime != ServiceLifetime.Singleton)
                {
                    yield return new BevToolsDiagnostic(
                        "di.captive",
                        BevToolsDiagnosticSeverity.Error,
                        $"Singleton {service.ServiceTypeName} captures {dependency.Lifetime.ToString().ToLowerInvariant()} {dependency.ServiceTypeName}",
                        $"{service.ImplementationName} takes {dependency.ServiceTypeName} in its constructor. The singleton keeps the first {dependency.Lifetime.ToString().ToLowerInvariant()} instance forever, so per-circuit state leaks across users and disposed services are used.",
                        "Inject IServiceScopeFactory (or a factory) into the singleton, or make the dependency a singleton if it is stateless.",
                        Fingerprint: $"di.captive:{service.Index}:{dependency.Index}");
                }
                else if (service.Lifetime == ServiceLifetime.Scoped && dependency.Lifetime == ServiceLifetime.Transient && dependency.ImplementationType is not null && typeof(IDisposable).IsAssignableFrom(dependency.ImplementationType))
                {
                    yield return new BevToolsDiagnostic(
                        "di.transient-disposable",
                        BevToolsDiagnosticSeverity.Info,
                        $"{service.ServiceTypeName} holds transient disposable {dependency.ServiceTypeName}",
                        "Transient disposables resolved inside a scope are tracked by the scope until it ends; on Blazor Server that is the whole circuit lifetime.",
                        "Prefer scoped registration for disposable services on Blazor Server.",
                        Fingerprint: $"di.transient-disposable:{service.Index}:{dependency.Index}");
                }
            }

            // counted by parameter: a collection of many registrations is one thing the constructor takes
            if (service.DependencyParameterCount >= 8)
            {
                yield return new BevToolsDiagnostic(
                    "di.large-graph",
                    BevToolsDiagnosticSeverity.Info,
                    $"{service.ServiceTypeName} has {service.DependencyParameterCount} constructor dependencies",
                    "Dependencies: " + string.Join(", ", service.Dependencies.Select(d => d.ServiceTypeName)),
                    "Large constructors are a maintainability signal, not a bug; consider splitting responsibilities.",
                    Fingerprint: $"di.large-graph:{service.Index}");
            }
        }

        foreach (var cycle in FindCycles())
        {
            yield return new BevToolsDiagnostic(
                "di.cycle",
                BevToolsDiagnosticSeverity.Error,
                "Circular dependency: " + string.Join(" → ", cycle.Select(c => c.ServiceTypeName)) + " → " + cycle[0].ServiceTypeName,
                "Resolving any service in the cycle throws at runtime.",
                "Break the cycle with a Lazy<T>, a factory, or an event-based design.",
                Fingerprint: "di.cycle:" + string.Join(",", cycle.Select(c => c.Index)));
        }
    }
}

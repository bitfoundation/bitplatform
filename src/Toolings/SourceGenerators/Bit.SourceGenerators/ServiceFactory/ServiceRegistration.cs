namespace Bit.SourceGenerators;

internal readonly record struct ServiceRegistration(
    // the intercepted method: AddScoped, TryAddSingleton and the like
    string MethodName,
    string Lifetime,
    bool IsTryAdd,
    // AddScoped<TService>(): the service is its own implementation
    bool IsSelf,
    string ServiceType,
    string ImplementationType,
    EquatableArray<string> Arguments,
    bool UsesValueTypeDefault,
    int LocationVersion,
    string LocationData,
    string LocationDisplay);

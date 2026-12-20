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
    // the constructor's parameter types, which the arguments are resolved into before it runs
    EquatableArray<string> ArgumentTypes,
    // a [FromKeyedServices] parameter, resolved through the keyed helpers
    bool UsesKeys,
    int LocationVersion,
    string LocationData,
    string LocationDisplay);

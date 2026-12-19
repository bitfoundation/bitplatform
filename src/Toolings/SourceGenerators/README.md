# bit Source Generators

A set of source generators to improve code quality and application performance.

Each generator writes code only for the types it looks for, so the package builds in any C# project, with or without ASP.NET Core, controllers or components. It needs a compiler from the .NET 9.0.300 SDK or newer.

## AutoInject

Fields and properties marked `[AutoInject]` in a partial class are injected: a component gets an `[Inject]` property for each, and any other class gets a constructor that takes them, along with those of its base classes.

## Blazor SetParametersAsync

A partial component that derives from `ComponentBase` and has `[Parameter]` or `[CascadingParameter]` properties gets a `SetParametersAsync` override that assigns each parameter directly, so Blazor's own assignment, which finds the properties through reflection, doesn't run. It also collects unmatched values into a `CaptureUnmatchedValues` parameter. Whenever a parameter view holds something the override can't assign the way Blazor would, it hands the whole view to Blazor. No override is written for a class that declares `SetParametersAsync` itself or derives from one that does.

## HttpClient proxy

Each interface that derives from `IAppController` gets an implementation that calls its controller over `HttpClient`, and `AddTypedHttpClients` (named after `BitHttpClientProxyName` when it is set) registers them all.

## Service factories

The project's own calls to `AddSingleton`, `AddScoped` and `AddTransient` on `IServiceCollection` with one or two type arguments and no other argument, and their `TryAdd` forms, register the same service with a factory written at compile time, `sp => new TImplementation(...)`. Microsoft.Extensions.DependencyInjection then creates the service without reading its constructor through reflection, which on Blazor WebAssembly runs on the interpreter.

Each constructor parameter is resolved the way the container resolves it: `GetRequiredService`, a parameter with a default value through `GetService` falling back to that value, `[FromKeyedServices]` through the keyed getters. Lifetimes, disposal and `TryAdd` stay the same.

A call is left as it is when the container could build the service differently: an implementation with more than one public constructor, or none, an abstract or open generic one, a type argument that is itself a type parameter, a constructor parameter marked `[ServiceKey]` or passed by reference, keyed registrations, `TryAddEnumerable`, a partial implementation class other than one whose constructor AutoInject writes, and types the generated code can't reach.

- A service registered this way has a factory on its `ServiceDescriptor` and no `ImplementationType`.
- `ValidateOnBuild` can't see a factory's dependencies, so a missing one shows up when the service is first resolved.
- The generated code uses C# interceptors: the package adds `Bit.SourceGenerators.Generated` to the project's `InterceptorsNamespaces`, and nothing is written for a project with a language version below C# 12 or without that namespace.

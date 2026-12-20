# bit Source Generators

A set of source generators to improve code quality and application performance.

Each generator writes code only for the types it looks for, so the package builds in any C# project, with or without ASP.NET Core, controllers or components. It needs a compiler from the .NET 9.0.300 SDK or newer.

## AutoInject

Fields and properties marked `[AutoInject]` in a partial class are injected: a component gets an `[Inject]` property for each, and any other class gets a constructor that takes them, along with those of its base classes.

## Blazor SetParametersAsync

A partial component that derives from `ComponentBase` and has `[Parameter]` or `[CascadingParameter]` properties gets a `SetParametersAsync` override that assigns each parameter directly, so Blazor's own assignment, which finds the properties through reflection, doesn't run. It assigns the parameters of the classes between it and `ComponentBase` too, and collects unmatched values into a `CaptureUnmatchedValues` parameter. Whenever a parameter view holds something the override can't assign the way Blazor would, it hands the whole view to Blazor before assigning anything, so no setter runs twice; so does the override of a class that isn't sealed when it runs for a derived class. Parameters are assigned in the order the view holds them, as Blazor assigns them.

Only a class that declares a parameter itself gets one, and not an abstract one, whose parameters the overrides of its derived classes assign; nor does a class none of whose parameters the override could assign. No override is written for a class that declares `SetParametersAsync` itself or derives from one that does, other than one this generator wrote in a referenced assembly. A value of the wrong type, or a setter that throws, fails with Blazor's own message. A parameter the generated code would get a diagnostic for naming (obsolete with an error or a diagnostic ID of its own, experimental, or marked for trimming or AOT, on the property, its setter or its type), or can't name at all (an explicit interface implementation, a pointer or ref struct type, a type from an assembly the project doesn't reference), is left to Blazor. A `file` class gets no override. A partial class that declares no base class gets one only when it is a component through a `.razor` file: a top-level class of the file's name, with as many type parameters as the file has `@typeparam` directives, in the namespace the file compiles into (its own `@namespace`; or that of the nearest `_Imports.razor` above it where the project places it, which for a linked file is its `Link`, followed by the folders between the two on disk; or the root namespace followed by the folders of the file's place in the project, each part made an identifier as Razor makes it), and without an `@inherits` of the file's own or from an `_Imports.razor`.

A `.razor` part is compiled by the Razor generator, which before the .NET 11 SDK does it out of this one's sight (from .NET 11 its declarations are in view, and count as C# does), so every `.razor` file whose name compiles into a class's name (as Razor makes a name an identifier: `Foo-Bar.razor` is `Foo_Bar`; a linked file is named by its `Link`) counts as a possible part of it, wherever it sits:

- when one may declare a parameter (an attribute list naming `Parameter` or `PersistentState`, on one line or several, whatever its other attributes' arguments hold; a public property with any attribute other than `[Inject]`, `[EditorRequired]` or `[Obsolete]`; or an alias of a parameter attribute through `@using` in the file or an `_Imports.razor` above it, or a C# `global using` alias of any attribute other than those three), unmatched values are left to Blazor, and so are the parameters of the bases below it;
- when one may declare a member named after a base's parameter (as far as reading the declarations of its `@code` tells, or with an `@inject` of its own or of an `_Imports.razor` above it), that parameter is left to Blazor;
- when one mentions `SetParametersAsync`, no override is written.

## HttpClient proxy

Each interface that derives from `IAppController` gets an implementation that calls its controller over `HttpClient`, and `AddTypedHttpClients` (named after `BitHttpClientProxyName` when it is set) registers them all.

## Service factories

The project's own calls to `AddSingleton`, `AddScoped` and `AddTransient` on `IServiceCollection` with one or two type arguments and no other argument, and their `TryAdd` forms, get a factory written at compile time, `sp => new TImplementation(...)`.

The factory is used only where Microsoft.Extensions.DependencyInjection would otherwise build the service through reflection: where the runtime doesn't compile dynamic code (Blazor WebAssembly, iOS, Native AOT), or where the app turns the container's compiling engine off (`Microsoft.Extensions.DependencyInjection.DisableDynamicEngine`). There the container creates the service without reading its constructor through reflection, which on Blazor WebAssembly runs on the interpreter. Everywhere else the call registers the service by type, as written, since the container compiles what it builds there.

Each constructor parameter is resolved the way the container resolves it: a required one must be registered, a parameter with a default value gets that value when nothing is registered for it, `[FromKeyedServices]` reads the keyed service, and a service registered with a factory that returns null reaches the constructor as null. A missing dependency fails with the container's message, and a circular dependency (the same registration again while its constructor's parameters are resolved) throws the container's `InvalidOperationException` instead of recursing until the stack runs out. Lifetimes, disposal, `TryAdd` and `TryAddEnumerable` stay the same.

A call is left as it is when the container could build the service differently: an implementation with more than one public constructor, or none, an abstract or open generic one, a type argument that is itself a type parameter or is nested in a generic type that takes one, a constructor parameter marked `[ServiceKey]`, or marked `[FromKeyedServices]` with a key and of a type the container provides itself (`IServiceProvider`, `IServiceScopeFactory`, `IServiceProviderIsService`, `IServiceProviderIsKeyedService`, which the container before version 11 reports as registered under any key), passed by reference, with a default value C# counts only with `[Optional]` (`[DefaultParameterValue]` alone), of a native integer type with a default value (which the container refuses), or of an interface type with static abstract members, keyed registrations, `TryAddEnumerable`, calls with a factory or an instance, a partial implementation class other than one whose constructor AutoInject writes, types the generated code can't reach, and constructors or types the generated code would get a warning or an error for (obsolete with an error or a diagnostic ID of its own, experimental, or marked for trimming or AOT).

Where the factory is used:

- the service's `ServiceDescriptor` has a factory and no `ImplementationType`, so code that looks a registration up by its `ImplementationType` doesn't find it. Register such a service with `services.Add(ServiceDescriptor.Scoped<TService, TImplementation>())` (or `Singleton`, `Transient`), which the generator leaves alone;
- `ValidateOnBuild` can't look into a factory, so a missing dependency shows up when the service is first resolved, with the container's message;
- `ValidateScopes` still refuses a singleton that takes a scoped service, and a transient resolved from the root provider that does, when the service is resolved rather than when the provider is built. The message is the container's when the service that takes the scoped one is built by a factory here; when one the container builds by type comes between them, it names the nearest one built by a factory here instead of the one the container would. One exception: a singleton that takes a scoped `IEnumerable<T>` registered as a service of its own gets the message of one that takes scoped services of `T`, which from version 9 of the container names `T` rather than the `IEnumerable<T>`;
- likewise a circular dependency is found when a registration built by a factory here comes round again. The message is the container's when every service on the path is built by a factory here; a service the container builds by type in between, or a factory of another project, is left out of the path it names, and a cycle through an `IEnumerable<T>` (a composite that takes every registration of its own service) is named by the registration that came round again rather than by the `IEnumerable<T>`;
- a factory resolves its constructor's parameters one after another, so when one of them is missing the ones before it have already been created (a singleton among them stays), where the container, which reads the whole graph first, creates none.

To keep every check the container makes while developing, turn the factories off in Debug builds: `<BitServiceFactories Condition="'$(Configuration)' == 'Debug'">false</BitServiceFactories>`.

To turn the generator off, set `<BitServiceFactories>false</BitServiceFactories>` in the project.

The generated code uses C# interceptors: the package adds `Bit.SourceGenerators.Generated` to the project's `InterceptorsNamespaces`, and nothing is written for a project with a language version below C# 12, without that namespace, or targeting a framework without `RuntimeFeature.IsDynamicCodeCompiled` and `IServiceProviderIsService`.

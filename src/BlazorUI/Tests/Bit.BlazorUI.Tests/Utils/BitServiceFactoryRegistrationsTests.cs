using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Bit.BlazorUI.Legacy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// The packages register their services with factories written by hand (<c>sp =&gt; new BitX(...)</c>), so the container
/// builds them without reading their constructors through reflection. A factory compiles against the constructor, but a
/// parameter added to it with a default value compiles too and is then never given the registered service: every factory
/// must still ask the container for each parameter of the constructor it calls.
/// </summary>
[TestClass]
public class BitServiceFactoryRegistrationsTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task EveryFactoryResolvesEveryParameterOfTheConstructorItCalls(bool trySingleton)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IJSRuntime, TestJsRuntime>();
        services.AddScoped<IBitAiTransport, SilentTransport>();
        services.AddBitBlazorUIExtrasServices(trySingleton, accentColor: _ => { });
        services.AddBitBlazorUIAIServices(trySingleton: trySingleton);
        services.AddBitBlazorUILegacyServices(trySingleton);

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();

        var checkedTypes = new List<string>();

        foreach (var descriptor in services.Where(d => d.IsKeyedService is false && d.ImplementationFactory is not null &&
                                                       d.ServiceType.Assembly.GetName().Name!.StartsWith("Bit.BlazorUI", System.StringComparison.Ordinal)))
        {
            var recorder = new RecordingServiceProvider(descriptor.Lifetime == ServiceLifetime.Singleton ? provider : scope.ServiceProvider);
            var instance = descriptor.ImplementationFactory!(recorder);
            var type = instance.GetType();

            // a factory that hands out a service registered on its own (sp => sp.GetRequiredService<BitX>()) builds nothing
            if (recorder.Requested.Contains(type) || type.Assembly.GetName().Name!.StartsWith("Bit.BlazorUI", System.StringComparison.Ordinal) is false) continue;

            var constructor = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance).OrderByDescending(c => c.GetParameters().Length).First();
            var missed = constructor.GetParameters()
                .Where(p => p.ParameterType != typeof(System.IServiceProvider) && recorder.Requested.Contains(p.ParameterType) is false)
                .Select(p => $"{p.ParameterType.Name} {p.Name}")
                .ToList();

            Assert.IsEmpty(missed, $"The factory of {descriptor.ServiceType.Name} doesn't resolve these parameters of {type.Name}'s constructor: {string.Join(", ", missed)}");
            checkedTypes.Add(type.Name);
        }

        CollectionAssert.IsSubsetOf(new[] { "BitThemeManager", "BitModalService", "BitMessageBoxService", "BitAccentColorService", "BitExtraServices", "BitAiChatSessionFactory", "BitMarkdownServiceLegacy", "BitCommandPaletteBrowserStorageHistoryStore" }, checkedTypes);
    }

    private sealed class RecordingServiceProvider(System.IServiceProvider inner) : System.IServiceProvider
    {
        public HashSet<System.Type> Requested { get; } = [];

        public object? GetService(System.Type serviceType)
        {
            Requested.Add(serviceType);

            // IEnumerable<T> asks for every T
            if (serviceType.IsGenericType && serviceType.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            {
                Requested.Add(serviceType.GetGenericArguments()[0]);
            }

            return inner.GetService(serviceType);
        }
    }

    private sealed class SilentTransport : IBitAiTransport
    {
        public async IAsyncEnumerable<BitAiEvent> StreamAsync(BitAiRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            yield return new BitAiMessageStartedEvent();
            await Task.CompletedTask;
        }
    }
}

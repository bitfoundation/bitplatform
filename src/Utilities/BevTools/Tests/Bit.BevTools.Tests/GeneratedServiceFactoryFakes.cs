using Microsoft.Extensions.DependencyInjection;

namespace Bit.SourceGenerators.Generated;

// Shaped like the class Bit.SourceGenerators' ServiceFactorySourceGenerator writes into a project: in its namespace,
// named after it, with static factories that call the implementation's constructor.
internal static class FakeServiceFactoryInterceptors
{
    public static Bit.BevTools.Tests.ServiceGraphTests.ScopedThing Create_0(IServiceProvider sp)
        => new(sp.GetRequiredService<Bit.BevTools.Tests.ServiceGraphTests.IRepo>());

    public static Bit.BevTools.Tests.ServiceGraphTests.KeyedCaptor Create_1(IServiceProvider sp)
        => new(sp.GetRequiredKeyedService<Bit.BevTools.Tests.ServiceGraphTests.IRepo>("primary"));

    public static Bit.BevTools.Tests.ServiceGraphTests.RepoHost Create_2(IServiceProvider sp)
        => new(sp.GetServices<Bit.BevTools.Tests.ServiceGraphTests.IRepo>());
}

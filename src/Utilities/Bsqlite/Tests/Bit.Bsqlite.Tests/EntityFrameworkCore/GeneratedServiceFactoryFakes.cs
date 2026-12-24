using Bit.Bsqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.SourceGenerators.Generated;

// Shaped like the class Bit.SourceGenerators writes into an app for its registrations by type: in its namespace,
// named after it, with static factories that call the implementation's constructor.
internal static class FakeServiceFactoryInterceptors
{
    public static BsqliteFileSystemStorageProvider Create_0(IServiceProvider sp)
        => new(sp.GetService<BsqliteFileSystemStorageOptions>());
}

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bit.Bsync;

/// <summary>Registers <see cref="BsyncRetentionService"/>.</summary>
public static partial class BitBsyncServerAspNetCore
{
    /// <summary>
    /// Purges tombstones and receipts older than <see cref="BsyncRetentionOptions.MaxOfflineHorizon"/> (default 45 days) in
    /// every <see cref="IBsyncRetentionTarget"/> registered as a service or listed in the options. Invalid options (a receipt
    /// horizon shorter than the offline horizon) fail the host at startup.
    /// </summary>
    public static IServiceCollection AddSyncRetention(this IServiceCollection services, Action<BsyncRetentionOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddOptions<BsyncRetentionOptions>()
            .Configure(options => configure?.Invoke(options))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<BsyncRetentionOptions>, SyncRetentionOptionsValidator>();
        services.AddHostedService<BsyncRetentionService>();
        return services;
    }

    private sealed class SyncRetentionOptionsValidator : IValidateOptions<BsyncRetentionOptions>
    {
        public ValidateOptionsResult Validate(string? name, BsyncRetentionOptions options) =>
            options.Validate() is [_, ..] problems ? ValidateOptionsResult.Fail(problems) : ValidateOptionsResult.Success;
    }
}

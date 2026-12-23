using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bit.Bsync;

/// <summary>Runs <see cref="BsyncRetention"/> on its interval in an ASP.NET Core host (task D5).</summary>
public sealed class BsyncRetentionService(IOptions<BsyncRetentionOptions> options, IEnumerable<IBsyncRetentionTarget> targets, ILogger<BsyncRetentionService> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var retention = new BsyncRetention(options.Value, targets);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var (tombstones, receipts) = await retention.RunOnceAsync(stoppingToken).ConfigureAwait(false);
                if (tombstones + receipts > 0)
                {
                    logger.LogInformation("Retention purged {Tombstones} tombstone(s) and {Receipts} receipt(s).", tombstones, receipts);
                }
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                // A failed run changes nothing; the next one tries again.
                logger.LogWarning(error, "A retention run failed.");
            }

            try
            {
                await Task.Delay(options.Value.Interval, options.Value.TimeProvider, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}

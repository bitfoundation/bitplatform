using Microsoft.Extensions.Logging;
using Npgsql;

namespace Bit.Bsync;

/// <summary>The <c>NOTIFY</c> channel commits are announced on (P7): what a notification says, how it is sent and how it is heard.</summary>
internal static class BsyncPostgreSqlCommitChannel
{
    /// <summary>The channel used unless the application names another.</summary>
    public const string DefaultName = "bsync_commits";

    /// <summary>Commits are announced after this delay, so a burst of commits in one scope costs one NOTIFY.</summary>
    public static readonly TimeSpan NotifyDelay = TimeSpan.FromMilliseconds(20);

    // A connection dropped without being closed (a NAT's idle timeout) only looks quiet, and Npgsql's own keepalive is off
    // by default: a listener that heard nothing for this long asks the server for an answer, within the timeout.
    private static readonly TimeSpan ProbeInterval = TimeSpan.FromSeconds(10);
    private const int ProbeTimeoutSeconds = 5;

    /// <summary>Throws when <paramref name="channel"/> is not a name <c>LISTEN</c> and <c>pg_notify</c> read alike.</summary>
    public static void Validate(string channel, string parameter)
    {
        if (channel is not { Length: > 0 and <= 63 }
            || !(char.IsAsciiLetterLower(channel[0]) || channel[0] == '_')
            || !channel.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_'))
        {
            throw new ArgumentException("The NOTIFY channel uses 1..63 lower-case letters, digits and underscores, and starts with a letter or underscore.", parameter);
        }
    }

    /// <summary>What a notification says: who committed, in which collection and scope, and whether in a caller's transaction.</summary>
    public static string Payload(string instance, string collection, string scope, bool callerTransaction = false) =>
        callerTransaction ? $"{instance}\u001f{collection}\u001f{scope}\u001fc" : $"{instance}\u001f{collection}\u001f{scope}";

    /// <summary>
    /// The collection and scope of a commit <paramref name="instance"/> has not announced to its own subscribers: another
    /// instance's, or one of a caller's transaction. Null for its own commits and for anything else sent on the channel.
    /// </summary>
    public static (string Collection, string Scope)? Read(string payload, string instance)
    {
        var parts = payload.Split('\u001f');
        return parts.Length is 3 or 4 && (parts[0] != instance || (parts.Length == 4 && parts[3] == "c")) ? (parts[1], parts[2]) : null;
    }

    /// <summary>Sends <paramref name="payloads"/> in one statement.</summary>
    public static async Task NotifyAsync(NpgsqlDataSource source, string channel, string[] payloads)
    {
        await using var command = source.CreateCommand("SELECT pg_notify($1, s) FROM unnest($2::text[]) AS s");
        command.Parameters.Add(new() { Value = channel });
        command.Parameters.Add(new() { Value = payloads });
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Hands every notification's payload to <paramref name="received"/> until <paramref name="stopping"/>, on one connection
    /// that is replaced when it fails or goes silent. <paramref name="listener"/> names the listener in the log.
    /// </summary>
    public static async Task ListenAsync(NpgsqlDataSource source, string channel, Action<string> received, string listener, ILogger? logger, CancellationToken stopping)
    {
        var delay = TimeSpan.FromMilliseconds(200);
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await using var connection = await source.OpenConnectionAsync(stopping).ConfigureAwait(false);
                connection.Notification += (_, e) => received(e.Payload);

                // Validated as a lower-case identifier, so quoting keeps the name exactly as pg_notify sends it.
                await using (var listen = new NpgsqlCommand($"LISTEN \"{channel}\"", connection))
                {
                    await listen.ExecuteNonQueryAsync(stopping).ConfigureAwait(false);
                }

                delay = TimeSpan.FromMilliseconds(200);
                while (!stopping.IsCancellationRequested)
                {
                    if (!await connection.WaitAsync(ProbeInterval, stopping).ConfigureAwait(false))
                    {
                        await using var probe = new NpgsqlCommand("SELECT 1", connection) { CommandTimeout = ProbeTimeoutSeconds };
                        await probe.ExecuteNonQueryAsync(stopping).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // P7: any fault restarts the listener with backoff, and is logged; hints are best effort (protocol §8).
                logger?.LogWarning(error, "The Bsync commit listener of {Listener} failed; reconnecting in {Delay}.", listener, delay);
                try
                {
                    await Task.Delay(delay, stopping).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, TimeSpan.FromSeconds(30).Ticks));
            }
        }
    }
}

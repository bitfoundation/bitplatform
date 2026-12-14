using System.Collections.Frozen;

namespace Bit.Bmail;

/// <summary>
/// The domains of disposable email services, embedded at build time (DisposableEmailDomains.targets) and read the
/// first time an address is checked.
/// </summary>
internal static class BmailDisposableDomains
{
    private const string ResourceName = "Bit.Bmail.DisposableEmailDomains.txt";

    private static readonly Lazy<FrozenSet<string>> domains = new(Load);

    internal static FrozenSet<string> Domains => domains.Value;

    /// <summary>
    /// Whether the lower-case, ASCII <paramref name="domain"/> or one of its parents is listed: <c>mail.example.com</c>,
    /// then <c>example.com</c>, but never the bare top-level domain.
    /// </summary>
    internal static bool Contains(string domain)
    {
        while (domain.Contains('.', StringComparison.Ordinal))
        {
            if (domains.Value.Contains(domain))
                return true;

            domain = domain[(domain.IndexOf('.', StringComparison.Ordinal) + 1)..];
        }

        return false;
    }

    private static FrozenSet<string> Load()
    {
        using var stream = typeof(BmailDisposableDomains).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The {ResourceName} resource is missing from {typeof(BmailDisposableDomains).Assembly.GetName().Name}.");
        using var reader = new StreamReader(stream);

        var list = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            line = line.Trim();
            if (line.Length > 0 && line.StartsWith('#') is false)
            {
                list.Add(line.ToLowerInvariant());
            }
        }

        return list.ToFrozenSet(StringComparer.Ordinal);
    }
}

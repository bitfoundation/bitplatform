using System.Security.Claims;

namespace Bit.Bsync;

/// <summary>
/// Who is calling an authority and in which scope. Built by the host from authenticated state (never from
/// request bodies), and passed identically by HTTP endpoints and in-process callers so both enforce the
/// same rules (I18).
/// </summary>
/// <param name="Principal">The authenticated caller. Unauthenticated callers have an identity with <c>IsAuthenticated == false</c>.</param>
/// <param name="Scope">
/// The data partition the caller may see (for example a tenant id), derived by the host from
/// <paramref name="Principal"/>. Feeds, receipts and checkpoints never cross scopes.
/// </param>
public sealed record BsyncCallContext(ClaimsPrincipal Principal, string Scope)
{
    /// <summary>An unauthenticated caller in the <c>default</c> scope (tests and single-user hosts).</summary>
    public static BsyncCallContext Anonymous { get; } = new(new ClaimsPrincipal(new ClaimsIdentity()), "default");

    /// <summary>The membership bucket a rules pull reads (C1); set by the authority, never by callers.</summary>
    internal string? Bucket { get; init; }
}

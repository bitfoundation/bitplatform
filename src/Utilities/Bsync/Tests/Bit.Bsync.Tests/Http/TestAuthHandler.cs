using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bit.Bsync.Tests.Http;

/// <summary>Authenticates from test headers; absent headers mean an anonymous caller.</summary>
public sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string UserHeader = "X-Test-User";
    public const string TenantHeader = "X-Test-Tenant";

    /// <summary>Comma-separated <c>project</c> claims (C1 rules conformance).</summary>
    public const string ProjectsHeader = "X-Test-Projects";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserHeader, out var user))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        // The user and tenant may be percent-encoded: a header value loses leading and trailing spaces.
        var claims = new List<Claim> { new(ClaimTypes.Name, Uri.UnescapeDataString(user!)) };
        if (Request.Headers.TryGetValue(TenantHeader, out var tenant))
        {
            claims.Add(new Claim("tenant", Uri.UnescapeDataString(tenant!)));
        }

        if (Request.Headers.TryGetValue(ProjectsHeader, out var projects))
        {
            claims.AddRange(projects.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => new Claim("project", p)));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}

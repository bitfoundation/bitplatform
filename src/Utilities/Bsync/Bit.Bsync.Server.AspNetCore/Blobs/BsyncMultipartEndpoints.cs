using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Bit.Bsync;

/// <summary>
/// Additive, authenticated schema-1 multipart control routes. Existing blob routes are unchanged. Every request must carry
/// <c>Bsync-Protocol: 1</c> (A12, as the blob routes with <see cref="BsyncBlobEndpointOptions.RequireProtocolHeader"/>): the
/// custom header makes every browser call CORS-preflighted, so a cross-site page cannot start, complete or abort an upload
/// with the user's cookies. Without it the answer is <c>400 invalid-request</c>; another version is <c>400 upgrade-required</c>.
/// </summary>
internal static class BsyncMultipartEndpoints
{
    /// <summary>
    /// Resolves the provider from current authenticated context on every request. The provider must bind durable sessions
    /// to that scope/account generation, enforce size limits, reconcile remote receipts, verify final bytes before granting
    /// access, and coordinate revocation with completion. Return null only for explicit unsupported capability (501).
    /// Never resolve a provider from a client-supplied scope or session id. Signed replies are marked no-store. A provider
    /// throws <see cref="KeyNotFoundException"/> for an operation or session it no longer holds (aborted, or swept after
    /// inactivity); the route answers 410 Gone, and the client drops its resume state and starts a new operation.
    /// </summary>
    internal static RouteGroupBuilder MapBitBsyncMultipartUploads(IEndpointRouteBuilder endpoints,
        Func<HttpContext, CancellationToken, Task<IBsyncMultipartUploadProtocol?>> resolveAuthorizedProvider,
        string prefix = "sync/multipart")
    {
        ArgumentNullException.ThrowIfNull(resolveAuthorizedProvider);
        var group = endpoints.MapGroup(prefix.Trim('/')).RequireAuthorization();
        async Task<IBsyncMultipartUploadProtocol?> Resolve(HttpContext http)
        {
            http.Response.Headers.CacheControl = "no-store";
            if (http.User.Identity?.IsAuthenticated != true) { http.Response.StatusCode = 401; return null; }
            var protocol = http.Request.Headers["Bsync-Protocol"];
            if (protocol.Count != 1 || protocol[0] != BsyncEndpoints.ProtocolVersion)
            {
                await RefuseAsync(http, protocol.Count == 0 ? BsyncErrorCodes.InvalidRequest : BsyncErrorCodes.UpgradeRequired);
                return null;
            }

            var hash = http.Request.RouteValues["sha256"]?.ToString();
            if (hash?.Length != 64 || hash.Any(c => !char.IsAsciiHexDigit(c) || char.IsUpper(c))) { http.Response.StatusCode = 400; return null; }
            var provider = await resolveAuthorizedProvider(http, http.RequestAborted);
            if (provider is null) http.Response.StatusCode = 501;
            return provider;
        }
        static string Value(HttpContext http, string name) => http.Request.RouteValues[name]!.ToString()!;
        static async Task RefuseAsync(HttpContext http, string code)
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            http.Response.ContentType = "application/problem+json";
            await using var writer = new System.Text.Json.Utf8JsonWriter(http.Response.Body);
            writer.WriteStartObject();
            writer.WriteNumber("status", StatusCodes.Status400BadRequest);
            writer.WriteString("title", code);
            writer.WriteString("code", code);
            writer.WriteEndObject();
        }
        static async Task Gone(HttpContext http, Func<Task> call)
        {
            try { await call(); }
            catch (KeyNotFoundException) when (!http.Response.HasStarted) { http.Response.StatusCode = 410; }
        }
        group.MapPost("/{sha256}/start/{operationId}", (RequestDelegate)(async http =>
        {
            if (await Resolve(http) is not { } provider) return;
            if (!Guid.TryParseExact(Value(http, "operationId"), "N", out _) || !long.TryParse(http.Request.Query["size"], out var size) || size < 0)
            { http.Response.StatusCode = 400; return; }
            await Gone(http, async () =>
            {
                var session = await provider.StartAsync(Value(http, "operationId"), Value(http, "sha256"), size, cancellationToken: http.RequestAborted);
                if (session is null) { http.Response.StatusCode = 501; return; }
                await http.Response.WriteAsJsonAsync(session, BsyncMultipartServerJson.Default.BsyncMultipartUploadSession, cancellationToken: http.RequestAborted);
            });
        }));
        group.MapPost("/{sha256}/{sessionId}/part/{number:int}", (RequestDelegate)(async http =>
        {
            if (await Resolve(http) is not { } provider) return;
            if (!int.TryParse(Value(http, "number"), out var number) || number is < 1 or > 1000) { http.Response.StatusCode = 400; return; }
            await Gone(http, async () =>
            {
                var ticket = await provider.AuthorizePartAsync(Value(http, "sessionId"), Value(http, "sha256"), number, cancellationToken: http.RequestAborted);
                await http.Response.WriteAsJsonAsync(ticket, BsyncMultipartServerJson.Default.BsyncMultipartPartTicket, cancellationToken: http.RequestAborted);
            });
        }));
        group.MapPost("/{sha256}/{sessionId}/complete", (RequestDelegate)(async http =>
        {
            if (await Resolve(http) is not { } provider) return;
            await Gone(http, async () =>
            {
                var session = await provider.CompleteAsync(Value(http, "sessionId"), Value(http, "sha256"), cancellationToken: http.RequestAborted);
                await http.Response.WriteAsJsonAsync(session, BsyncMultipartServerJson.Default.BsyncMultipartUploadSession, cancellationToken: http.RequestAborted);
            });
        }));
        group.MapPost("/{sha256}/{sessionId}/abort", (RequestDelegate)(async http =>
        {
            if (await Resolve(http) is not { } provider) return;
            await Gone(http, async () =>
            {
                await provider.AbortAsync(Value(http, "sessionId"), Value(http, "sha256"), cancellationToken: http.RequestAborted);
                http.Response.StatusCode = 204;
            });
        }));
        return group;
    }
}

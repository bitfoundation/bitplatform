namespace Bit.BlazorUI;

/// <summary>
/// Where the browser sends a file itself, straight to the store, instead of through the provider
/// (<see cref="BitFileManagerProvider.GetUploadTargetAsync"/>): a presigned S3 address, an Azure SAS address, an endpoint of
/// the app's own. Once the browser has sent it, the file manager hands the target back to
/// <see cref="BitFileManagerProvider.CompleteUploadAsync"/>.
/// </summary>
/// <remarks>
/// On Blazor Server a file streamed through the provider crosses the circuit, which carries a few megabytes a second;
/// a target lets a large file go from the browser to the store at the speed of the network.
/// </remarks>
public sealed class BitFileManagerUploadTarget
{
    /// <summary>
    /// The address the browser sends the file to.
    /// </summary>
    public required string Url { get; init; }

    /// <summary>
    /// The HTTP method of the request. Defaults to <c>PUT</c>.
    /// </summary>
    public string Method { get; init; } = "PUT";

    /// <summary>
    /// The headers the request carries, if any.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Headers { get; init; }

    /// <summary>
    /// The name of the form field the file goes in, for a <c>multipart/form-data</c> request; or null to send the file
    /// as the whole body of the request, as a presigned address expects.
    /// </summary>
    public string? FormField { get; init; }

    /// <summary>
    /// Anything of the provider's own that <see cref="BitFileManagerProvider.CompleteUploadAsync"/> needs to find the
    /// uploaded file again.
    /// </summary>
    public object? State { get; init; }
}

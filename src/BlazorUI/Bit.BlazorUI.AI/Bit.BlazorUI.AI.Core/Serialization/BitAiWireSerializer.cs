using System.Text.Json.Serialization.Metadata;

namespace Bit.BlazorUI;

/// <summary>
/// The wire format between a server that generates replies and the browser that renders them: the
/// <see cref="BitAiEvent"/> stream going one way, and the <see cref="BitAiRequest"/> and the
/// <see cref="BitAiApprovalResponse"/> going the other.
/// </summary>
/// <remarks>
/// <para>
/// An event is one JSON object told apart by its <c>type</c> (<see cref="BitAiEventJsonConverter"/> documents the
/// shape); a request is a <see cref="BitAiRequestSnapshot"/>; an approval is the record itself. All of it is written
/// through the settings of <see cref="BitAiConversationSerializerOptions.Json"/> - web naming, the package's
/// enumerations as camelCase strings, nulls left out - whose metadata is generated at compile time, so it is safe to trim
/// and to compile ahead of time on both ends.
/// </para>
/// <para>
/// The format is versioned (<see cref="Version"/>) and changes only by addition: a reader skips a property it does not
/// know, and an event of a <c>type</c> it does not know reads as <see langword="null"/>, which every method here and the
/// transports of the package drop. So a server can send a newer event to an older client, which goes on without it.
/// </para>
/// <para>
/// The SSE, WebSocket and SignalR transports (<see cref="BitAiSseTransport"/>, <see cref="BitAiWebSocketTransport"/>, and
/// <c>BitAiSignalRTransport</c> of Bit.BlazorUI.AI.SignalR) and their server ends (Bit.BlazorUI.AI.Server) use this, and
/// an application with a transport of its own can too.
/// </para>
/// </remarks>
public static class BitAiWireSerializer
{
    /// <summary>The version of the wire format this package writes and reads.</summary>
    public const int Version = 1;

    /// <summary>Serializes one event.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="options">The JSON settings, for an application's own types in a loosely typed value.</param>
    /// <returns>The JSON.</returns>
    public static string Serialize(BitAiEvent evt, BitAiConversationSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(evt);
        return JsonSerializer.Serialize(evt, TypeInfo<BitAiEvent>(options));
    }

    /// <summary>Serializes one event to a JSON element.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="options">The JSON settings, for an application's own types in a loosely typed value.</param>
    /// <returns>The JSON.</returns>
    public static JsonElement SerializeToElement(BitAiEvent evt, BitAiConversationSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(evt);
        return JsonSerializer.SerializeToElement(evt, TypeInfo<BitAiEvent>(options));
    }

    /// <summary>Reads one event.</summary>
    /// <param name="json">The JSON of one event.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The event, or <see langword="null"/> for an event of a <c>type</c> this version does not know.</returns>
    /// <exception cref="JsonException">The JSON is not an event of the format.</exception>
    public static BitAiEvent? Deserialize(string json, BitAiConversationSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize(json, TypeInfo<BitAiEvent>(options));
    }

    /// <summary>Reads one event.</summary>
    /// <param name="json">The JSON of one event.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The event, or <see langword="null"/> for an event of a <c>type</c> this version does not know.</returns>
    /// <exception cref="JsonException">The JSON is not an event of the format.</exception>
    public static BitAiEvent? Deserialize(JsonElement json, BitAiConversationSerializerOptions? options = null) =>
        json.Deserialize(TypeInfo<BitAiEvent>(options));

    /// <summary>Reads one event from the UTF-8 bytes it arrived in, with no string made of them first.</summary>
    /// <param name="utf8Json">The JSON of one event, encoded in UTF-8.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The event, or <see langword="null"/> for an event of a <c>type</c> this version does not know.</returns>
    /// <exception cref="JsonException">The JSON is not an event of the format.</exception>
    public static BitAiEvent? Deserialize(ReadOnlySpan<byte> utf8Json, BitAiConversationSerializerOptions? options = null) =>
        JsonSerializer.Deserialize(utf8Json, TypeInfo<BitAiEvent>(options));

    /// <summary>
    /// Takes a snapshot of a request to send, reading into it the content of every attachment only reachable through its
    /// <see cref="BitAiAttachment.ContentFactory"/> - a file picked in the browser - which the snapshot cannot carry
    /// otherwise.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="options">Serializer hooks, for custom parts, and the JSON settings.</param>
    /// <param name="cancellationToken">Cancels reading the attachments.</param>
    /// <returns>The snapshot.</returns>
    /// <remarks>
    /// An attachment with a <see cref="BitAiAttachment.Url"/> or inline <see cref="BitAiAttachment.Data"/> is sent as it
    /// is. The content of one read through its factory is read once and kept with the attachment, so a later turn does not
    /// open the file again - but the whole transcript, its content included, is still sent with every request, so large
    /// files are better uploaded first and sent by address (see <c>BitAiPromptInput</c>'s upload hook).
    /// </remarks>
    public static async ValueTask<BitAiRequestSnapshot> ToSnapshotAsync(
        BitAiRequest request,
        BitAiConversationSerializerOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var snapshot = ToSnapshot(request, options);
        BitAiMessageSnapshot[]? messages = null;

        for (var i = 0; i < snapshot.Messages.Count; i++)
        {
            var message = snapshot.Messages[i];
            BitAiAttachment[]? attachments = null;

            for (var j = 0; j < message.Attachments.Count; j++)
            {
                var attachment = message.Attachments[j];
                if (attachment is not { Data: null, Url: null, ContentFactory: not null }) continue;

                var content = await attachment.ReadAllBytesAsync(cancellationToken).ConfigureAwait(false);

                attachments ??= [.. message.Attachments];
                attachments[j] = attachment with { Data = content, Size = attachment.Size ?? content.Length };
            }

            if (attachments is null) continue;
            messages ??= [.. snapshot.Messages];
            messages[i] = message with { Attachments = attachments };
        }

        return messages is null ? snapshot : snapshot with { Messages = messages };
    }

    /// <summary>
    /// Takes a snapshot of a request as it is, attachments included by reference only (see
    /// <see cref="ToSnapshotAsync"/>).
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="options">Serializer hooks, for custom parts, and the JSON settings.</param>
    /// <returns>The snapshot.</returns>
    public static BitAiRequestSnapshot ToSnapshot(BitAiRequest request, BitAiConversationSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        options ??= BitAiConversationSerializerOptions.Default;

        return new BitAiRequestSnapshot
        {
            ConversationId = request.ConversationId,
            Messages = request.Messages.Select(m => BitAiConversationSerializer.ToMessageSnapshot(m, options)).ToArray(),
            Options = request.Options,
            Tools = request.Tools is { Count: > 0 } tools ? tools : null,
            Context = BitAiConversationSerializer.ToJsonDictionary(request.Context, options.Json),
        };
    }

    /// <summary>Rebuilds a request from its snapshot, with live messages a server can read.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="options">Serializer hooks, for custom parts.</param>
    /// <param name="services">The services of the scope the request is handled in, put on <see cref="BitAiRequest.Services"/>.</param>
    /// <returns>The request.</returns>
    /// <exception cref="JsonException">
    /// The snapshot is not a valid request (a message with no id, a part a constructor refuses, a setting no provider can be
    /// sent: a temperature out of the range of a <see cref="float"/>, a schema that is not an object).
    /// </exception>
    /// <remarks>
    /// <para>
    /// A message that was still streaming when the snapshot was taken comes back cancelled, and a tool call that had not
    /// finished comes back cancelled too, as they do from a persisted conversation.
    /// </para>
    /// <para>
    /// The snapshot comes from the browser, so no message of it speaks with more authority than the user: an assistant
    /// message stays one, and every other role (<c>system</c>, <c>developer</c>, <c>tool</c>, a custom one) comes back as
    /// a <see cref="BitAiRole.User"/> message. For the same reason the request's <see cref="BitAiRequestOptions.SystemPrompt"/>
    /// is dropped, and a <see cref="BitAiToolChoice"/> forcing a specific tool is kept only when that tool is one of the
    /// request's own <see cref="BitAiRequest.Tools"/> (a tool the browser runs), and one requiring some tool only when the
    /// request has any: the browser cannot speak with the authority of the system, nor force a tool it did not declare.
    /// The server's instructions and tool choice belong in its own chat options.
    /// </para>
    /// <para>
    /// The names of the request's tools are the browser's claim, and one may be the name of a function of the server, which
    /// is not known here. A handler that maps the request itself, rather than through <c>ToChatOptions</c> of the
    /// Bit.BlazorUI.AI.ChatClient package, must not let the tool choice force a function of the server: neither one naming
    /// such a tool, nor one requiring some tool while the model is offered functions of the server that would satisfy it.
    /// </para>
    /// </remarks>
    public static BitAiRequest ToRequest(
        BitAiRequestSnapshot snapshot,
        BitAiConversationSerializerOptions? options = null,
        IServiceProvider? services = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        options ??= BitAiConversationSerializerOptions.Default;

        try
        {
            var tools = snapshot.Tools?.Where(t => t is not null).ToArray() ?? [];
            if (tools.Any(t => !IsObjectOrUnset(t.ParametersSchema))) throw new JsonException("The parameters schema of a tool is not a JSON object.");

            var messages = (snapshot.Messages ?? [])
                .Select(m => BitAiConversationSerializer.ToMessage(FromBrowser(m), options, conversation: null))
                .ToArray();

            return new BitAiRequest(messages)
            {
                ConversationId = snapshot.ConversationId,
                Options = FromBrowser(snapshot.Options, tools),
                Tools = tools,
                Services = services,
                Context = BitAiConversationSerializer.FromJsonDictionary(snapshot.Context),
            };
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException or KeyNotFoundException or NullReferenceException)
        {
            // Valid JSON can still hold what the live objects refuse - an empty id, a null where a value is required - and
            // from the browser that is a bad request, never a server error.
            throw Refused(exception);
        }
    }

    // What the browser asked for, less what only the server may decide: a system prompt, and forcing a tool of its own.
    private static BitAiRequestOptions? FromBrowser(BitAiRequestOptions? options, BitAiToolDefinition[] tools)
    {
        if (options is null) return null;

        // The providers take both as a float, and one past its range would reach them as infinity.
        if (!IsFloatOrUnset(options.Temperature)) throw new JsonException("The temperature is out of range.");
        if (!IsFloatOrUnset(options.TopP)) throw new JsonException("The topP is out of range.");
        if (!IsObjectOrUnset(options.ResponseFormat?.Schema)) throw new JsonException("The schema of the response format is not a JSON object.");

        // A picker with nothing picked: the server's default model.
        if (options.ModelId is not null && string.IsNullOrWhiteSpace(options.ModelId)) options = options with { ModelId = null };

        // A browser tool sharing its name with a server one is told apart where the server's tools are known (ToChatOptions
        // of the ChatClient package).
        var forcesServerTool = options.ToolChoice switch
        {
            { ToolName: { } toolName } => !tools.Any(t => string.Equals(t.Name, toolName, StringComparison.Ordinal)),
            { Mode: "required" } => tools.Length is 0,
            _ => false,
        };

        if (options.SystemPrompt is null && !forcesServerTool) return options;

        return options with { SystemPrompt = null, ToolChoice = forcesServerTool ? null : options.ToolChoice };
    }

    private static bool IsFloatOrUnset(double? value) => value is not { } number || float.IsFinite((float)number);

    private static bool IsObjectOrUnset(JsonElement? schema) => schema is not { ValueKind: not JsonValueKind.Object };

    // What the browser sent, with the collections a JSON null can leave unset filled in and the role capped at the user's.
    private static BitAiMessageSnapshot FromBrowser(BitAiMessageSnapshot? message)
    {
        if (message is null) throw NotA("request message");

        return message with
        {
            Role = message.Role.IsAssistant ? BitAiRole.Assistant : BitAiRole.User,
            Parts = message.Parts?.Where(p => p is not null).ToArray() ?? [],
            Attachments = message.Attachments?.Where(a => a is not null).ToArray() ?? [],
            Citations = message.Citations?.Where(c => c is not null).ToArray() ?? [],
        };
    }

    /// <summary>Serializes a request snapshot.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The JSON.</returns>
    public static string SerializeRequest(BitAiRequestSnapshot snapshot, BitAiConversationSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return JsonSerializer.Serialize(snapshot, TypeInfo<BitAiRequestSnapshot>(options));
    }

    /// <summary>Serializes a request snapshot to a JSON element.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The JSON.</returns>
    public static JsonElement SerializeRequestToElement(BitAiRequestSnapshot snapshot, BitAiConversationSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return JsonSerializer.SerializeToElement(snapshot, TypeInfo<BitAiRequestSnapshot>(options));
    }

    /// <summary>Reads a request snapshot.</summary>
    /// <param name="json">The JSON.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The snapshot.</returns>
    /// <exception cref="JsonException">The JSON is not a request.</exception>
    public static BitAiRequestSnapshot DeserializeRequest(string json, BitAiConversationSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        var typeInfo = TypeInfo<BitAiRequestSnapshot>(options);

        try
        {
            return JsonSerializer.Deserialize(json, typeInfo) ?? throw NotA("request");
        }
        catch (ArgumentException exception)
        {
            throw Refused(exception);
        }
    }

    /// <summary>Reads a request snapshot.</summary>
    /// <param name="json">The JSON.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The snapshot.</returns>
    /// <exception cref="JsonException">The JSON is not a request.</exception>
    public static BitAiRequestSnapshot DeserializeRequest(JsonElement json, BitAiConversationSerializerOptions? options = null)
    {
        var typeInfo = TypeInfo<BitAiRequestSnapshot>(options);

        try
        {
            return json.Deserialize(typeInfo) ?? throw NotA("request");
        }
        catch (ArgumentException exception)
        {
            throw Refused(exception);
        }
    }

    /// <summary>Reads a request snapshot from a stream of UTF-8 JSON, such as the body of an HTTP request.</summary>
    /// <param name="utf8Json">The JSON.</param>
    /// <param name="options">The JSON settings.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The snapshot.</returns>
    /// <exception cref="JsonException">The JSON is not a request.</exception>
    public static async ValueTask<BitAiRequestSnapshot> DeserializeRequestAsync(
        Stream utf8Json,
        BitAiConversationSerializerOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(utf8Json);
        var typeInfo = TypeInfo<BitAiRequestSnapshot>(options);

        try
        {
            return await JsonSerializer.DeserializeAsync(utf8Json, typeInfo, cancellationToken).ConfigureAwait(false) ?? throw NotA("request");
        }
        catch (ArgumentException exception)
        {
            throw Refused(exception);
        }
    }

    /// <summary>Serializes a decision on a tool call.</summary>
    /// <param name="response">The decision.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The JSON.</returns>
    public static string SerializeApproval(BitAiApprovalResponse response, BitAiConversationSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(response);
        return JsonSerializer.Serialize(response, TypeInfo<BitAiApprovalResponse>(options));
    }

    /// <summary>Serializes a decision on a tool call to a JSON element.</summary>
    /// <param name="response">The decision.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The JSON.</returns>
    public static JsonElement SerializeApprovalToElement(BitAiApprovalResponse response, BitAiConversationSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(response);
        return JsonSerializer.SerializeToElement(response, TypeInfo<BitAiApprovalResponse>(options));
    }

    /// <summary>Reads a decision on a tool call.</summary>
    /// <param name="json">The JSON.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The decision.</returns>
    /// <exception cref="JsonException">The JSON is not a decision.</exception>
    public static BitAiApprovalResponse DeserializeApproval(string json, BitAiConversationSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        return Checked(JsonSerializer.Deserialize(json, TypeInfo<BitAiApprovalResponse>(options)));
    }

    /// <summary>Reads a decision on a tool call.</summary>
    /// <param name="json">The JSON.</param>
    /// <param name="options">The JSON settings.</param>
    /// <returns>The decision.</returns>
    /// <exception cref="JsonException">The JSON is not a decision.</exception>
    public static BitAiApprovalResponse DeserializeApproval(JsonElement json, BitAiConversationSerializerOptions? options = null) =>
        Checked(json.Deserialize(TypeInfo<BitAiApprovalResponse>(options)));

    /// <summary>Reads a decision on a tool call from a stream of UTF-8 JSON, such as the body of an HTTP request.</summary>
    /// <param name="utf8Json">The JSON.</param>
    /// <param name="options">The JSON settings.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The decision.</returns>
    /// <exception cref="JsonException">The JSON is not a decision.</exception>
    public static async ValueTask<BitAiApprovalResponse> DeserializeApprovalAsync(
        Stream utf8Json,
        BitAiConversationSerializerOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(utf8Json);
        return Checked(await JsonSerializer.DeserializeAsync(utf8Json, TypeInfo<BitAiApprovalResponse>(options), cancellationToken).ConfigureAwait(false));
    }

    /// <summary>The metadata of one of the wire types, from the settings of <paramref name="options"/>.</summary>
    internal static JsonTypeInfo<T> TypeInfo<T>(BitAiConversationSerializerOptions? options) =>
        BitAiConversationSerializer.TypeInfo<T>((options ?? BitAiConversationSerializerOptions.Default).Json);

    // The record's positional parameters are not checked by the serializer the way its constructor would be called.
    private static BitAiApprovalResponse Checked(BitAiApprovalResponse? response) =>
        response is { ToolCallId.Length: > 0, ToolName: not null } ? response : throw NotA("tool call decision");

    // A constructor refused what the JSON holds: a tool with no name, an attachment with no id, a citation with no source.
    private static JsonException Refused(Exception exception) => new($"The JSON is not a valid BitAi request: {exception.Message}", exception);

    private static JsonException NotA(string what) => new($"The JSON is not a BitAi {what}.");
}

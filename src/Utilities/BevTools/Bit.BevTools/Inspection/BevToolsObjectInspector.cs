using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Bit.BevTools;

/// <summary>
/// Safe, bounded, lazy object inspection. Never mutates values, catches throwing getters, redacts sensitive members
/// and credential-shaped values, never walks configuration or key material, detects cycles along the expansion path,
/// caps strings and collections, and reads no more than <see cref="ValueAccess"/> allows.
/// </summary>
[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Reads the members a value has: one trimming removed was never read, and a type Native AOT shows no members of is shown by its name.")]
[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Reads the members a value has: one trimming removed was never read, and a type Native AOT shows no members of is shown by its name.")]
public sealed class BevToolsObjectInspector
{
    private static readonly ConcurrentDictionary<Type, MemberInfo[]> MemberCache = new();
    private static readonly ConcurrentDictionary<Type, bool> IgnoredMemberCache = new();
    private static readonly ConcurrentDictionary<Type, PropertyInfo?> PairNameCache = new();
    private static readonly ConcurrentDictionary<Type, string?> ConfigurationTypeCache = new();
    private readonly BevToolsRedactor _redactor;
    // Per instance, unlike the caches above: which members are sensitive depends on the redactor's name patterns.
    private readonly ConcurrentDictionary<Type, bool> _sensitiveMemberCache = new();
    private readonly IReadOnlyDictionary<Type, BevToolsValueFormatter> _formatters;
    private readonly int _maxItems;
    private readonly int _maxString;
    private readonly int _maxDepth;

    public BevToolsObjectInspector(BevToolsOptions options, BevToolsRedactor redactor, IReadOnlyDictionary<Type, BevToolsValueFormatter>? formatters = null, BevToolsValueAccess valueAccess = BevToolsValueAccess.Full)
    {
        _redactor = redactor;
        _formatters = formatters ?? new Dictionary<Type, BevToolsValueFormatter>();
        _maxItems = Math.Max(1, options.MaxCollectionItems);
        _maxString = Math.Max(16, options.MaxStringLength);
        _maxDepth = Math.Max(1, options.MaxInspectionDepth);
        ValueAccess = valueAccess;
    }

    /// <summary>How much of an application value this inspector reads; see <see cref="BevToolsValueAccess"/>.</summary>
    public BevToolsValueAccess ValueAccess { get; }

    public BevToolsInspectedNode Describe(string name, object? value, string path = "", MemberInfo? member = null) => Describe(name, value, path, member, null);

    /// <summary>
    /// Describes a value BevTools itself attached to a timeline event (a render cause, a batch number, a provider
    /// name), as opposed to an application value. Shown even when <see cref="ValueAccess"/> is
    /// <see cref="BevToolsValueAccess.None"/>, but never more than scalars then: an extension's event can carry anything.
    /// </summary>
    public BevToolsInspectedNode DescribeMetadata(string name, object? value) =>
        _redactor.IsSensitiveName(name)
            ? new BevToolsInspectedNode(name, value?.GetType() is { } rt ? BevToolsTypeNames.Short(rt) : null, BevToolsRedactor.RedactedValue, BevToolsNodeKind.Redacted, "", false)
            : DescribeCore(name, value, "", null, ValueAccess == BevToolsValueAccess.None ? BevToolsValueAccess.Shallow : ValueAccess);

    /// <summary>
    /// The items of a list of strings in a timeline event's data that may be shown one by one, each redacted, or null
    /// when only <see cref="DescribeMetadata"/>'s summary may. A render's changed fields and parameters may be at any
    /// access: they are displays the session captured under its own <see cref="ValueAccess"/> and redacted then
    /// (<c>BevToolsRenderTracker.CaptureStateDiff</c>). Any other list holds an extension's values, whose items only
    /// <see cref="BevToolsValueAccess.Full"/> shows. The timeline panel and both exporters ask this, so none of them shows
    /// more than the others.
    /// </summary>
    internal IEnumerable<string?>? EventDataItems(IReadOnlyDictionary<string, object?> data, string key, object? value) =>
        value is IEnumerable<string> strings && (data is BevToolsRenderEventData || ValueAccess == BevToolsValueAccess.Full) && !_redactor.IsSensitiveName(key)
            ? strings.Select(item => item is null ? null : BevToolsRedactor.RedactText(item))
            : null;

    private BevToolsInspectedNode Describe(string name, object? value, string path, MemberInfo? member, List<object>? ancestors)
    {
        // A sensitive name hides the value whatever its type: a token can be a byte[], a char[] or a custom struct
        // just as easily as a string, and over-redaction is the safe direction for a security control.
        var sensitive = member is not null ? _redactor.IsSensitive(member) : _redactor.IsSensitiveName(name);
        if (sensitive)
        {
            return new BevToolsInspectedNode(name, value?.GetType() is { } rt ? BevToolsTypeNames.Short(rt) : null, BevToolsRedactor.RedactedValue, BevToolsNodeKind.Redacted, path, false);
        }

        if (ValueAccess == BevToolsValueAccess.None && value is not null)
        {
            // The type is shown, not the value: what kind of thing a parameter holds is structure, what it holds is data.
            return new BevToolsInspectedNode(name, value is string ? "string" : BevToolsTypeNames.Short(value.GetType()), BevToolsRedactor.HiddenValue, BevToolsNodeKind.Redacted, path, false);
        }

        return DescribeCore(name, value, path, ancestors, ValueAccess);
    }

    /// <summary>
    /// Describes a value BevTools did not see itself, from what was kept of it when it was logged: its type, its
    /// <c>ToString</c> when short (<paramref name="text"/>, null when it was not), and its count. Bit.BevTools.Loader keeps
    /// values that way before a session exists (<c>BevToolsLoaderOptions.AutoStart</c>), since keeping the object would
    /// keep what it references alive and show its state at the attach rather than when it was logged. The rules are
    /// <see cref="Describe(string, object?, string, MemberInfo?)"/>'s; where one needs the value itself - an extension's
    /// formatter, a special type's state, a pair's name - the type is shown instead: less than for a live value, never
    /// something else.
    /// </summary>
    internal BevToolsInspectedNode DescribeDetached(string name, Type type, string? text, int? count)
    {
        var typeName = BevToolsTypeNames.Short(type);
        if (_redactor.IsSensitiveName(name))
        {
            return new BevToolsInspectedNode(name, typeName, BevToolsRedactor.RedactedValue, BevToolsNodeKind.Redacted, "", false);
        }

        if (ValueAccess == BevToolsValueAccess.None)
        {
            return new BevToolsInspectedNode(name, typeName, BevToolsRedactor.HiddenValue, BevToolsNodeKind.Redacted, "", false);
        }

        if (ConfigurationDisplay(type) is { } configuration)
        {
            return new BevToolsInspectedNode(name, typeName, configuration, BevToolsNodeKind.Special, "", false);
        }

        if ((ValueAccess == BevToolsValueAccess.Full && HasFormatter(type)) || IsDescribedByState(type))
        {
            return new BevToolsInspectedNode(name, typeName, typeName, BevToolsNodeKind.Special, "", false);
        }

        if (typeof(IDictionary).IsAssignableFrom(type))
        {
            return new BevToolsInspectedNode(name, typeName, count is null ? typeName : $"{typeName} ({count} entries)", BevToolsNodeKind.Dictionary, "", false, count);
        }

        if (typeof(IEnumerable).IsAssignableFrom(type))
        {
            return new BevToolsInspectedNode(name, typeName, count is null ? typeName + " (enumerable)" : $"{typeName} ({count} items)", BevToolsNodeKind.Collection, "", false, count);
        }

        return new BevToolsInspectedNode(name, typeName, ValueAccess == BevToolsValueAccess.Full ? SummarizeDetached(type, text) : typeName, BevToolsNodeKind.Object, "", false);
    }

    /// <summary>
    /// A value of which only the name and type were kept, its code never run (Bit.BevTools.Loader, where the session that
    /// attaches reads no values): shown as under <see cref="BevToolsValueAccess.None"/>, a sensitive name redacted.
    /// </summary>
    internal BevToolsInspectedNode DescribeUnread(string name, Type? type)
    {
        if (type is null)
        {
            return new BevToolsInspectedNode(name, null, "null", BevToolsNodeKind.Null, "", false);
        }

        var typeName = type == typeof(string) ? "string" : BevToolsTypeNames.Short(type);
        return _redactor.IsSensitiveName(name)
            ? new BevToolsInspectedNode(name, typeName, BevToolsRedactor.RedactedValue, BevToolsNodeKind.Redacted, "", false)
            : new BevToolsInspectedNode(name, typeName, BevToolsRedactor.HiddenValue, BevToolsNodeKind.Redacted, "", false);
    }

    /// <summary>
    /// Whether a value of the type may be shown by its <c>ToString</c>: not when a member of it would be redacted, since
    /// a record or a ToString override prints its members. The rule every object summary follows, for a text read
    /// outside the inspector (a log scope's).
    /// </summary>
    internal bool MayShowToString(Type type) => !HasSensitiveMember(type);

    /// <summary><see cref="Summarize"/> over the text a value's <c>ToString</c> gave when it was logged.</summary>
    private string SummarizeDetached(Type type, string? text)
    {
        // A pair's name decides whether its value may be shown, and the name was not kept.
        if (text is null || IsPairType(type))
        {
            return BevToolsTypeNames.Short(type);
        }

        var toStringDeclaringType = type.GetMethod("ToString", Type.EmptyTypes)?.DeclaringType;
        if (type.IsValueType && toStringDeclaringType == type && !HasSensitiveMember(type))
        {
            return BevToolsRedactor.LooksLikeSecret(text) ? BevToolsTypeNames.Short(type) + " (" + BevToolsRedactor.RedactedValue + ")" : text;
        }

        if (toStringDeclaringType is not null && toStringDeclaringType != typeof(object) && toStringDeclaringType != typeof(ValueType) && !HasSensitiveMember(type)
            && text.Length <= 120 && !_redactor.IsSensitiveName(text) && !BevToolsRedactor.LooksLikeSecret(text))
        {
            return text;
        }

        return BevToolsTypeNames.Short(type);
    }

    /// <summary>The shape <see cref="PairNameIsSensitive"/> reads a name from: a Value (or Values) next to a Key, Name or Type.</summary>
    private static bool IsPairType(Type type) =>
        (type.GetProperty("Value", BindingFlags.Public | BindingFlags.Instance) is not null || type.GetProperty("Values", BindingFlags.Public | BindingFlags.Instance) is not null)
        && Array.Exists((string[])["Key", "Name", "Type"], candidate => type.GetProperty(candidate, BindingFlags.Public | BindingFlags.Instance) is not null);

    private bool HasFormatter(Type type)
    {
        if (_formatters.Count == 0)
        {
            return false;
        }

        for (var t = type; t is not null; t = t.BaseType)
        {
            if (_formatters.ContainsKey(t))
            {
                return true;
            }
        }

        return Array.Exists(type.GetInterfaces(), _formatters.ContainsKey);
    }

    /// <summary>The types <see cref="TrySpecial"/> describes from the value's state, which a detached value no longer has.</summary>
    private static bool IsDescribedByState(Type type) =>
        typeof(Delegate).IsAssignableFrom(type) || typeof(Type).IsAssignableFrom(type) || typeof(Task).IsAssignableFrom(type)
        || typeof(Exception).IsAssignableFrom(type) || typeof(Stream).IsAssignableFrom(type) || typeof(IJSObjectReference).IsAssignableFrom(type)
        || typeof(IJSRuntime).IsAssignableFrom(type) || typeof(IServiceProvider).IsAssignableFrom(type) || typeof(System.Linq.IQueryable).IsAssignableFrom(type)
        || typeof(CancellationTokenSource).IsAssignableFrom(type) || type == typeof(CancellationToken) || type == typeof(JsonElement)
        || type == typeof(ElementReference) || type == typeof(EventCallback)
        || (type.IsGenericType && type.GetGenericTypeDefinition() is var definition && (definition == typeof(EventCallback<>) || definition == typeof(RenderFragment<>)));

    /// <summary>Resolves the children of the node at <paramref name="path"/> relative to <paramref name="root"/>.</summary>
    public IReadOnlyList<BevToolsInspectedNode> Children(object? root, string path)
    {
        // Only Full access expands anything; refusing here as well keeps a caller holding an old path from walking in.
        if (ValueAccess != BevToolsValueAccess.Full)
        {
            return [];
        }

        var ancestors = new List<object>();
        object? current;
        try
        {
            current = Resolve(root, path, ancestors);
        }
        catch (Exception ex)
        {
            return [new BevToolsInspectedNode("error", null, "«" + ex.GetType().Name + ": " + BevToolsRedactor.RedactText(ex.Message) + "»", BevToolsNodeKind.Error, path, false)];
        }

        if (current is null)
        {
            return [];
        }

        return ChildrenOf(current, path, ancestors);
    }

    private IReadOnlyList<BevToolsInspectedNode> ChildrenOf(object value, string path, List<object> ancestors)
    {
        var result = new List<BevToolsInspectedNode>();
        ancestors.Add(value);
        try
        {
            if (value is IDictionary dictionary)
            {
                var i = 0;
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (i++ >= _maxItems)
                    {
                        result.Add(new BevToolsInspectedNode("…", null, $"{dictionary.Count - _maxItems} more items", BevToolsNodeKind.Special, path, false));
                        break;
                    }

                    // Described by key, so a sensitive key ("Authorization", "password") hides its value the way a
                    // sensitive member does, and the way Flatten already hides it from diffs.
                    var key = FormatKey(entry.Key);
                    result.Add(Describe(key, entry.Value, path + "[" + key + "]", null, ancestors));
                }

                return result;
            }

            if (value is IEnumerable enumerable and not string)
            {
                var i = 0;
                foreach (var item in enumerable)
                {
                    if (i >= _maxItems)
                    {
                        result.Add(new BevToolsInspectedNode("…", null, "more items not shown", BevToolsNodeKind.Special, path, false));
                        break;
                    }

                    result.Add(DescribeCore("[" + i + "]", item, path + "[" + i + "]", ancestors, BevToolsValueAccess.Full));
                    i++;
                }

                return result;
            }

            var pairNameIsSensitive = PairNameIsSensitive(value);
            foreach (var member in GetMembers(value.GetType()))
            {
                var childPath = path.Length == 0 ? member.Name : path + "." + member.Name;
                if (_redactor.IsSensitive(member) || (pairNameIsSensitive && IsPairValueMember(member)))
                {
                    result.Add(new BevToolsInspectedNode(member.Name, BevToolsTypeNames.Short(MemberType(member)), BevToolsRedactor.RedactedValue, BevToolsNodeKind.Redacted, childPath, false));
                    continue;
                }

                object? childValue;
                try
                {
                    childValue = GetValue(member, value);
                }
                catch (Exception ex)
                {
                    var inner = ex is TargetInvocationException { InnerException: { } ie } ? ie : ex;
                    result.Add(new BevToolsInspectedNode(member.Name, BevToolsTypeNames.Short(MemberType(member)), "«threw " + inner.GetType().Name + "»", BevToolsNodeKind.Error, childPath, false));
                    continue;
                }

                result.Add(DescribeCore(member.Name, childValue, childPath, ancestors, BevToolsValueAccess.Full));
            }

            return result;
        }
        finally
        {
            ancestors.RemoveAt(ancestors.Count - 1);
        }
    }

    private BevToolsInspectedNode DescribeCore(string name, object? value, string path, List<object>? ancestors, BevToolsValueAccess access)
    {
        if (value is null)
        {
            return new BevToolsInspectedNode(name, null, "null", BevToolsNodeKind.Null, path, false);
        }

        var type = value.GetType();
        var typeName = BevToolsTypeNames.Short(type);

        if (ancestors is not null && !type.IsValueType && value is not string)
        {
            foreach (var ancestor in ancestors)
            {
                if (ReferenceEquals(ancestor, value))
                {
                    return new BevToolsInspectedNode(name, typeName, "«circular reference»", BevToolsNodeKind.Circular, path, false);
                }
            }
        }

        if (ancestors is not null && ancestors.Count >= _maxDepth)
        {
            return new BevToolsInspectedNode(name, typeName, "«max depth»", BevToolsNodeKind.Special, path, false);
        }

        if (access == BevToolsValueAccess.Full && TryFormatWithExtension(value, out var formatted))
        {
            return new BevToolsInspectedNode(name, typeName, BevToolsRedactor.RedactText(formatted!), BevToolsNodeKind.Special, path, false);
        }

        if (value is string s)
        {
            // Credential-shaped text is redacted whatever its member is called; the rest of the text stays readable
            // ("Server=db;Password=«redacted»"), unless what is left still looks like a credential.
            var redacted = BevToolsRedactor.RedactText(s);
            if (!string.Equals(redacted, s, StringComparison.Ordinal))
            {
                var display = redacted == BevToolsRedactor.RedactedValue || BevToolsRedactor.LooksLikeSecret(redacted) ? BevToolsRedactor.RedactedValue : Quote(redacted);
                return new BevToolsInspectedNode(name, "string", display, BevToolsNodeKind.Redacted, path, false);
            }

            return new BevToolsInspectedNode(name, "string", Quote(s), BevToolsNodeKind.String, path, false);
        }

        if (value is Uri uri)
        {
            return new BevToolsInspectedNode(name, typeName, _redactor.RedactUrl(uri.OriginalString), BevToolsNodeKind.Primitive, path, false);
        }

        if (type.IsPrimitive || value is decimal or DateTime or DateTimeOffset or DateOnly or TimeOnly or TimeSpan or Guid or Version)
        {
            return new BevToolsInspectedNode(name, typeName, FormatPrimitive(value), BevToolsNodeKind.Primitive, path, false);
        }

        if (type.IsEnum)
        {
            return new BevToolsInspectedNode(name, typeName, value.ToString() ?? "", BevToolsNodeKind.Enum, path, false);
        }

        if (value is JsonElement { ValueKind: JsonValueKind.Object or JsonValueKind.Array } json)
        {
            var size = json.ValueKind == JsonValueKind.Object ? json.EnumerateObject().Count() + " properties" : json.GetArrayLength() + " items";
            return new BevToolsInspectedNode(name, typeName, access == BevToolsValueAccess.Full ? JsonDisplay(json) : typeName + " (" + size + ")", BevToolsNodeKind.Special, path, false);
        }

        if (TrySpecial(value, type, out var special))
        {
            return new BevToolsInspectedNode(name, typeName, special!, BevToolsNodeKind.Special, path, false);
        }

        if (value is IDictionary dictionary)
        {
            return new BevToolsInspectedNode(name, typeName, $"{typeName} ({dictionary.Count} entries)", BevToolsNodeKind.Dictionary, path, access == BevToolsValueAccess.Full && dictionary.Count > 0, dictionary.Count);
        }

        if (value is IEnumerable enumerable)
        {
            var count = TryCount(enumerable);
            var display = count is null ? typeName + " (enumerable)" : $"{typeName} ({count} items)";
            return new BevToolsInspectedNode(name, typeName, display, BevToolsNodeKind.Collection, path, access == BevToolsValueAccess.Full && count is null or > 0, count);
        }

        if (access != BevToolsValueAccess.Full)
        {
            // Not even ToString: a record prints every member, which is exactly what Shallow promises not to show.
            return new BevToolsInspectedNode(name, typeName, typeName, BevToolsNodeKind.Object, path, false);
        }

        var summary = Summarize(value, type);
        return new BevToolsInspectedNode(name, typeName, summary, BevToolsNodeKind.Object, path, GetMembers(type).Length > 0);
    }

    /// <summary>
    /// True for a name/value pair whose name is sensitive: a <c>KeyValuePair</c> keyed "Authorization", a claim of type
    /// "access_token", a cookie named "session-token". The value member of such a pair is a secret even though the
    /// member is called "Value", which is how request headers, claims and settings hold their credentials.
    /// </summary>
    private bool PairNameIsSensitive(object value)
    {
        var nameProperty = PairNameCache.GetOrAdd(value.GetType(), static type =>
        {
            if (type.GetProperty("Value", BindingFlags.Public | BindingFlags.Instance) is null && type.GetProperty("Values", BindingFlags.Public | BindingFlags.Instance) is null)
            {
                return null;
            }

            foreach (var candidate in (string[])["Key", "Name", "Type"])
            {
                if (type.GetProperty(candidate, BindingFlags.Public | BindingFlags.Instance) is { CanRead: true } property
                    && property.GetIndexParameters().Length == 0 && property.GetMethod?.IsPublic == true)
                {
                    return property;
                }
            }

            return null;
        });

        if (nameProperty is null)
        {
            return false;
        }

        try
        {
            return nameProperty.GetValue(value) is string pairName && _redactor.IsSensitiveName(pairName);
        }
        catch
        {
            // A name that cannot be read cannot clear the value either.
            return true;
        }
    }

    private static bool IsPairValueMember(MemberInfo member) => member.Name is "Value" or "Values";

    /// <summary>
    /// The configuration, options and credential types BevTools never walks, with what is shown instead. Configuration
    /// is where an app keeps its connection strings and keys under names no pattern can predict ("Smtp:Pass",
    /// "Jwt:SigningKey"), so the safe answer is to never read it rather than to hope the names give it away.
    /// </summary>
    private static string? ConfigurationDisplay(Type type) => ConfigurationTypeCache.GetOrAdd(type, static t =>
    {
        if (typeof(Microsoft.Extensions.Configuration.IConfiguration).IsAssignableFrom(t))
        {
            return "IConfiguration (configuration values are never read)";
        }

        if (typeof(Microsoft.Extensions.Configuration.IConfigurationProvider).IsAssignableFrom(t)
            || typeof(Microsoft.Extensions.Configuration.IConfigurationSource).IsAssignableFrom(t))
        {
            return BevToolsTypeNames.Short(t) + " (configuration values are never read)";
        }

        foreach (var iface in t.GetInterfaces())
        {
            if (iface.IsGenericType && iface.GetGenericTypeDefinition() is var definition
                && (definition == typeof(Microsoft.Extensions.Options.IOptions<>) || definition == typeof(Microsoft.Extensions.Options.IOptionsMonitor<>)
                    || definition == typeof(Microsoft.Extensions.Options.IOptionsSnapshot<>)))
            {
                return BevToolsTypeNames.Short(definition).Replace("<TOptions>", "") + "<" + BevToolsTypeNames.Short(iface.GetGenericArguments()[0]) + "> (bound configuration is never read)";
            }
        }

        if (typeof(System.Net.NetworkCredential).IsAssignableFrom(t) || typeof(System.Security.SecureString).IsAssignableFrom(t)
            || typeof(System.Security.Cryptography.AsymmetricAlgorithm).IsAssignableFrom(t) || typeof(System.Security.Cryptography.SymmetricAlgorithm).IsAssignableFrom(t)
            || typeof(System.Security.Cryptography.X509Certificates.X509Certificate).IsAssignableFrom(t))
        {
            return BevToolsTypeNames.Short(t) + " (credential, never read)";
        }

        return null;
    });

    private bool TryFormatWithExtension(object value, out string? formatted)
    {
        formatted = null;
        if (_formatters.Count == 0)
        {
            return false;
        }

        for (var t = value.GetType(); t is not null; t = t.BaseType)
        {
            if (_formatters.TryGetValue(t, out var formatter))
            {
                formatted = formatter(value);
                return formatted is not null;
            }
        }

        foreach (var iface in value.GetType().GetInterfaces())
        {
            if (_formatters.TryGetValue(iface, out var formatter))
            {
                formatted = formatter(value);
                return formatted is not null;
            }
        }

        return false;
    }

    private bool TrySpecial(object value, Type type, out string? display)
    {
        display = ConfigurationDisplay(type) ?? value switch
        {
            RenderFragment => "RenderFragment",
            Delegate d => "delegate " + (d.Method.DeclaringType is { } dt ? BevToolsTypeNames.Short(dt) + "." : "") + d.Method.Name,
            EventCallback ec => BevToolsEventCallbacks.Describe(ec),
            Type t => "typeof(" + BevToolsTypeNames.Short(t) + ")",
            Task task => "Task: " + task.Status,
            Exception ex => ex.GetType().Name + ": " + BevToolsRedactor.RedactText(ex.Message),
            JsonElement je => je.ValueKind == JsonValueKind.String ? StringDisplay(je.GetString() ?? "") : je.ToString(),
            ElementReference er => "ElementReference " + (string.IsNullOrEmpty(er.Id) ? "(unset)" : er.Id),
            IJSObjectReference => "IJSObjectReference",
            System.Linq.IQueryable q => "IQueryable<" + BevToolsTypeNames.Short(q.ElementType) + "> (not enumerated: evaluating it would run the query)",
            IJSRuntime => "IJSRuntime",
            IServiceProvider => "IServiceProvider",
            CancellationToken ct => "CancellationToken (" + (ct.IsCancellationRequested ? "cancelled" : "active") + ")",
            CancellationTokenSource cts => "CancellationTokenSource (" + (cts.IsCancellationRequested ? "cancelled" : "active") + ")",
            Stream st => BevToolsTypeNames.Short(st.GetType()) + (st.CanSeek ? $" ({st.Length} bytes)" : ""),
            _ => null,
        };

        if (display is null && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EventCallback<>))
        {
            display = BevToolsEventCallbacks.Describe(value);
        }

        if (display is null && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(RenderFragment<>))
        {
            display = "RenderFragment<T>";
        }

        return display is not null;
    }

    private string Summarize(object value, Type type)
    {
        if (type.IsValueType && type.GetMethod("ToString", Type.EmptyTypes)?.DeclaringType == type && !PairNameIsSensitive(value) && !HasSensitiveMember(type))
        {
            var text = SafeToString(value);
            return BevToolsRedactor.LooksLikeSecret(text) ? BevToolsTypeNames.Short(type) + " (" + BevToolsRedactor.RedactedValue + ")" : text;
        }

        if (PairNameIsSensitive(value))
        {
            // KeyValuePair<,>.ToString prints the value next to its key: "[Authorization, Bearer …]".
            return BevToolsTypeNames.Short(type) + " (" + BevToolsRedactor.RedactedValue + ")";
        }

        var toStringDeclaringType = type.GetMethod("ToString", Type.EmptyTypes)?.DeclaringType;
        if (toStringDeclaringType is not null && toStringDeclaringType != typeof(object) && toStringDeclaringType != typeof(ValueType) && !HasSensitiveMember(type))
        {
            // records and user ToString overrides print every member; show them only when short and clean.
            var str = SafeToString(value);
            if (str.Length <= 120 && !_redactor.IsSensitiveName(str) && !BevToolsRedactor.LooksLikeSecret(str))
            {
                return str;
            }
        }

        return BevToolsTypeNames.Short(type);
    }

    /// <summary>
    /// True when any member of the type would be redacted, in which case its ToString must not be shown. Asked for every
    /// object displayed, on every render when state is captured on render; the answer depends only on the type and this
    /// inspector's redactor, so it is worked out once per type.
    /// </summary>
    private bool HasSensitiveMember(Type type) => _sensitiveMemberCache.GetOrAdd(type, static (t, inspector) =>
    {
        var members = GetMembers(t);
        if (HasIgnoredMember(t) || (BevToolsNativeAot.IsRunning && (members.Length == 0 || !IsFrameworkOnly(t))))
        {
            // Native AOT shows only the members the app reads, which of an application type may be some of them only (one
            // it reads by name), so what its ToString prints can't be checked against the members shown.
            return true;
        }

        foreach (var member in members)
        {
            if (inspector._redactor.IsSensitive(member))
            {
                return true;
            }
        }

        return false;
    }, this);

    /// <summary>
    /// A type of the .NET or ASP.NET Core libraries whose generic arguments are such types too: a framework type's
    /// <c>ToString</c> prints what its arguments' print (<c>KeyValuePair&lt;string, Grant&gt;</c>), so one with an
    /// application type among them is the application's.
    /// </summary>
    private static bool IsFrameworkOnly(Type type)
    {
        if (type.HasElementType)
        {
            return type.GetElementType() is { } element && IsFrameworkOnly(element);
        }

        if (!IsFrameworkAssembly(type.Assembly.GetName().Name ?? ""))
        {
            return false;
        }

        return !type.IsGenericType || type.GetGenericArguments().All(IsFrameworkOnly);
    }

    /// <summary>
    /// The base class library and ASP.NET Core's shared framework, named one by one: <c>Microsoft.</c> alone is not
    /// enough, since packages such as Microsoft.Identity.Client or Microsoft.Graph are the application's as much as its own
    /// code is, and their objects can hold a token. So is System.IdentityModel.Tokens.Jwt, whose token prints its claims.
    /// </summary>
    internal static bool IsFrameworkAssembly(string assembly) =>
        assembly is "System" or "mscorlib" or "netstandard" or "Microsoft.CSharp" or "Microsoft.VisualBasic" or "Microsoft.JSInterop"
        || (assembly.StartsWith("System.", StringComparison.Ordinal) && !assembly.StartsWith("System.IdentityModel.", StringComparison.Ordinal))
        || assembly.StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal)
        || assembly.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal)
        || assembly.StartsWith("Microsoft.Win32.", StringComparison.Ordinal)
        || assembly.StartsWith("Microsoft.VisualBasic.", StringComparison.Ordinal);

    private static string SafeToString(object value)
    {
        try
        {
            return value.ToString() ?? "";
        }
        catch (Exception ex)
        {
            return "«ToString threw " + ex.GetType().Name + "»";
        }
    }

    private string Quote(string s)
    {
        if (s.Length > _maxString)
        {
            s = s[.._maxString] + "… (+" + (s.Length - _maxString).ToString(CultureInfo.InvariantCulture) + " chars)";
        }

        return "\"" + s.Replace("\n", "\\n").Replace("\r", "") + "\"";
    }

    private string StringDisplay(string s)
    {
        var redacted = BevToolsRedactor.RedactText(s);
        if (string.Equals(redacted, s, StringComparison.Ordinal))
        {
            return Quote(s);
        }

        return redacted == BevToolsRedactor.RedactedValue || BevToolsRedactor.LooksLikeSecret(redacted) ? BevToolsRedactor.RedactedValue : Quote(redacted);
    }

    private string JsonDisplay(JsonElement json)
    {
        var text = new StringBuilder();
        AppendJson(text, json, 0);
        return text.Length > _maxString ? text.ToString(0, _maxString) + "…" : text.ToString();
    }

    private void AppendJson(StringBuilder text, JsonElement json, int depth)
    {
        if (json.ValueKind is (JsonValueKind.Object or JsonValueKind.Array) && (depth >= _maxDepth || text.Length > _maxString))
        {
            text.Append('…');
            return;
        }

        var separator = "";
        switch (json.ValueKind)
        {
            case JsonValueKind.Object:
                text.Append('{');
                foreach (var property in json.EnumerateObject())
                {
                    if (text.Length > _maxString)
                    {
                        break;
                    }

                    text.Append(separator).Append('"').Append(property.Name).Append("\": ");
                    separator = ", ";
                    if (_redactor.IsSensitiveName(property.Name))
                    {
                        text.Append(BevToolsRedactor.RedactedValue);
                    }
                    else
                    {
                        AppendJson(text, property.Value, depth + 1);
                    }
                }

                text.Append('}');
                break;
            case JsonValueKind.Array:
                text.Append('[');
                foreach (var item in json.EnumerateArray())
                {
                    if (text.Length > _maxString)
                    {
                        break;
                    }

                    text.Append(separator);
                    separator = ", ";
                    AppendJson(text, item, depth + 1);
                }

                text.Append(']');
                break;
            case JsonValueKind.String:
                text.Append(StringDisplay(json.GetString() ?? ""));
                break;
            default:
                text.Append(json.GetRawText());
                break;
        }
    }

    private static string FormatPrimitive(object value) => value switch
    {
        DateTime dt => dt.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset dto => dto.ToString("O", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    private static string FormatKey(object? key) => key switch
    {
        null => "null",
        string s => s,
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => key.ToString() ?? "?",
    };

    private static int? TryCount(IEnumerable enumerable) => enumerable switch
    {
        ICollection c => c.Count,
        _ => enumerable.GetType().GetProperty("Count")?.GetValue(enumerable) as int?,
    };

    private static MemberInfo[] GetMembers(Type type) => MemberCache.GetOrAdd(type, static t =>
    {
        var props = t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && !Attribute.IsDefined(p, typeof(BevToolsIgnoreAttribute), true))
            .Where(p => p.GetMethod?.IsPublic == true)
            .Cast<MemberInfo>();
        var fields = t.GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Where(f => !Attribute.IsDefined(f, typeof(BevToolsIgnoreAttribute), true))
            .Cast<MemberInfo>();
        return props.Concat(fields).ToArray();
    });

    private static bool HasIgnoredMember(Type type) => IgnoredMemberCache.GetOrAdd(type, static t =>
        t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Any(p => Attribute.IsDefined(p, typeof(BevToolsIgnoreAttribute), true))
        || t.GetFields(BindingFlags.Public | BindingFlags.Instance).Any(f => Attribute.IsDefined(f, typeof(BevToolsIgnoreAttribute), true)));

    private static Type MemberType(MemberInfo member) => member is PropertyInfo p ? p.PropertyType : ((FieldInfo)member).FieldType;

    private static object? GetValue(MemberInfo member, object target) => member is PropertyInfo p ? p.GetValue(target) : ((FieldInfo)member).GetValue(target);

    /// <summary>
    /// Walks <paramref name="path"/> under the same rules <see cref="Describe(string, object?, string, MemberInfo?)"/>
    /// applies: a caller holding a crafted path (a frontend speaking the protocol) must not reach a value the panels
    /// show as not expandable, so configuration and key material end the walk wherever they appear, and so does the
    /// value of a pair whose name is sensitive.
    /// </summary>
    private object? Resolve(object? root, string path, List<object> ancestors)
    {
        var current = root;
        if (string.IsNullOrEmpty(path))
        {
            return NeverWalked(current) ? null : current;
        }

        foreach (var segment in ParsePath(path))
        {
            if (current is null || NeverWalked(current))
            {
                return null;
            }

            ancestors.Add(current);
            if (segment.IsIndex)
            {
                if (current is IDictionary && _redactor.IsSensitiveName(segment.Value))
                {
                    return null;
                }

                current = Index(current, segment.Value);
            }
            else
            {
                var member = GetMembers(current.GetType()).FirstOrDefault(m => m.Name == segment.Value)
                    ?? throw new InvalidOperationException($"Member '{segment.Value}' not found on {current.GetType().Name}.");
                if (_redactor.IsSensitive(member) || (IsPairValueMember(member) && PairNameIsSensitive(current)))
                {
                    return null;
                }

                current = GetValue(member, current);
            }
        }

        return NeverWalked(current) ? null : current;
    }

    private static bool NeverWalked(object? value) => value is not null && ConfigurationDisplay(value.GetType()) is not null;

    private static object? Index(object target, string key)
    {
        if (target is IDictionary dictionary)
        {
            foreach (DictionaryEntry entry in dictionary)
            {
                if (FormatKey(entry.Key) == key)
                {
                    return entry.Value;
                }
            }

            return null;
        }

        if (target is IEnumerable enumerable && int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
        {
            var i = 0;
            foreach (var item in enumerable)
            {
                if (i++ == index)
                {
                    return item;
                }
            }
        }

        return null;
    }

    private readonly record struct PathSegment(string Value, bool IsIndex);

    private static IEnumerable<PathSegment> ParsePath(string path)
    {
        var i = 0;
        while (i < path.Length)
        {
            if (path[i] == '.')
            {
                i++;
                continue;
            }

            if (path[i] == '[')
            {
                var end = path.IndexOf(']', i);
                if (end < 0)
                {
                    end = path.Length;
                }

                yield return new PathSegment(path[(i + 1)..end], true);
                i = end + 1;
                continue;
            }

            var next = i;
            while (next < path.Length && path[next] != '.' && path[next] != '[')
            {
                next++;
            }

            yield return new PathSegment(path[i..next], false);
            i = next;
        }
    }

    /// <summary>
    /// Produces a bounded path → display map used for change detection (state diffs, component field diffs).
    /// Delegates, render fragments, services and streams are summarized, never traversed.
    /// </summary>
    public Dictionary<string, string> Flatten(object? root, int maxDepth = 3, int maxItems = 25, int maxEntries = 400)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        FlattenInto(result, "", root, 0, maxDepth, maxItems, maxEntries, [], null, FlattenDeadline());
        return result;
    }

    /// <summary>
    /// Adds one named value to <paramref name="result"/>: its display under <paramref name="name"/> and its members
    /// below it ("name.Member", "name[0]"). The value's own entry is always written; the budget only stops the walk
    /// below it. <paramref name="maxEntries"/> counts the whole dictionary and <paramref name="deadline"/> comes from
    /// the caller, so a loop over several values (a component's parameters) shares one bounded budget.
    /// </summary>
    internal void FlattenNamed(Dictionary<string, string> result, string name, object? value, MemberInfo? member, int maxDepth, int maxItems, int maxEntries, long deadline) =>
        FlattenInto(result, name, value, 0, maxDepth, maxItems, maxEntries, [], member, deadline);

    /// <summary>The deadline for one Flatten pass started now. Application getters can be arbitrarily slow; inspection must not be.</summary>
    internal static long FlattenDeadline() => Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * FlattenBudgetSeconds);

    private const double FlattenBudgetSeconds = 0.05;

    private static bool OutOfBudget(Dictionary<string, string> result, int maxEntries, long deadline) =>
        result.Count >= maxEntries || Stopwatch.GetTimestamp() > deadline;

    private void FlattenJson(Dictionary<string, string> result, string path, JsonElement json, int depth, int maxDepth, int maxItems, int maxEntries, List<object> ancestors, long deadline)
    {
        var i = 0;
        if (json.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in json.EnumerateObject())
            {
                if (i++ >= maxItems || OutOfBudget(result, maxEntries, deadline))
                {
                    break;
                }

                var childPath = path.Length == 0 ? property.Name : path + "." + property.Name;
                if (_redactor.IsSensitiveName(property.Name))
                {
                    result[childPath] = BevToolsRedactor.RedactedValue;
                    continue;
                }

                FlattenInto(result, childPath, property.Value, depth + 1, maxDepth, maxItems, maxEntries, ancestors, null, deadline);
            }

            return;
        }

        foreach (var item in json.EnumerateArray())
        {
            if (i >= maxItems || OutOfBudget(result, maxEntries, deadline))
            {
                break;
            }

            FlattenInto(result, path + "[" + i + "]", item, depth + 1, maxDepth, maxItems, maxEntries, ancestors, null, deadline);
            i++;
        }
    }

    private void FlattenInto(Dictionary<string, string> result, string path, object? value, int depth, int maxDepth, int maxItems, int maxEntries, List<object> ancestors, MemberInfo? member, long deadline)
    {
        // The budget is checked before each child, not here: the node itself is always written, and a getter is never
        // invoked once the budget is spent.
        var node = Describe(member?.Name ?? path, value, path, member, ancestors);
        if (path.Length > 0)
        {
            result[path] = node.Display;
        }

        // JSON (a state provider that snapshots its state as JSON, a store's serialized slice) is shown as text but
        // diffed member by member, like any object: each property by its name, sensitive names redacted. Only at Full,
        // where an object is walked too; below it, JSON is the type and size its node shows.
        if (value is JsonElement { ValueKind: JsonValueKind.Object or JsonValueKind.Array } json && node.Kind is BevToolsNodeKind.Special && depth < maxDepth && ValueAccess == BevToolsValueAccess.Full)
        {
            FlattenJson(result, path, json, depth, maxDepth, maxItems, maxEntries, ancestors, deadline);
            return;
        }

        if (value is null || depth >= maxDepth || !node.IsExpandable || node.Kind is BevToolsNodeKind.Special)
        {
            return;
        }

        ancestors.Add(value);
        try
        {
            if (value is IDictionary dictionary)
            {
                var i = 0;
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (i++ >= maxItems || OutOfBudget(result, maxEntries, deadline))
                    {
                        break;
                    }

                    var key = FormatKey(entry.Key);
                    FlattenInto(result, path + "[" + key + "]", entry.Value, depth + 1, maxDepth, maxItems, maxEntries, ancestors, null, deadline);
                }
            }
            else if (value is ICollection collection)
            {
                // Only materialized collections are walked. Enumerating an arbitrary IEnumerable would run deferred
                // LINQ, EF queries or generators — inspection must never execute application logic with side effects.
                var i = 0;
                foreach (var item in collection)
                {
                    if (i >= maxItems || OutOfBudget(result, maxEntries, deadline))
                    {
                        break;
                    }

                    FlattenInto(result, path + "[" + i + "]", item, depth + 1, maxDepth, maxItems, maxEntries, ancestors, null, deadline);
                    i++;
                }
            }
            else
            {
                var pairNameIsSensitive = PairNameIsSensitive(value);
                foreach (var m in GetMembers(value.GetType()))
                {
                    if (OutOfBudget(result, maxEntries, deadline))
                    {
                        break;
                    }

                    var childPath = path.Length == 0 ? m.Name : path + "." + m.Name;
                    if (pairNameIsSensitive && IsPairValueMember(m))
                    {
                        result[childPath] = BevToolsRedactor.RedactedValue;
                        continue;
                    }

                    object? child;
                    try
                    {
                        child = _redactor.IsSensitive(m) ? BevToolsRedactor.RedactedValue : GetValue(m, value);
                    }
                    catch
                    {
                        result[childPath] = "«threw»";
                        continue;
                    }

                    FlattenInto(result, childPath, child, depth + 1, maxDepth, maxItems, maxEntries, ancestors, m, deadline);
                }
            }
        }
        finally
        {
            ancestors.RemoveAt(ancestors.Count - 1);
        }
    }

    /// <summary>Computes changed, added and removed entries between two flattened snapshots.</summary>
    public static List<BevToolsStateDiffEntry> Diff(IReadOnlyDictionary<string, string>? before, IReadOnlyDictionary<string, string> after)
    {
        var changes = new List<BevToolsStateDiffEntry>();
        before ??= new Dictionary<string, string>();
        foreach (var (path, newValue) in after)
        {
            if (!before.TryGetValue(path, out var oldValue))
            {
                changes.Add(new BevToolsStateDiffEntry(path, null, newValue));
            }
            else if (!string.Equals(oldValue, newValue, StringComparison.Ordinal))
            {
                changes.Add(new BevToolsStateDiffEntry(path, oldValue, newValue));
            }
        }

        foreach (var (path, oldValue) in before)
        {
            if (!after.ContainsKey(path))
            {
                changes.Add(new BevToolsStateDiffEntry(path, oldValue, null));
            }
        }

        return Collapse(changes);
    }

    /// <summary>
    /// Keeps only the most specific changed paths, so a changed list does not also report every element under it.
    /// Sorting first makes this O(n log n); the previous pairwise scan was quadratic and mutated the list it read.
    /// </summary>
    private static List<BevToolsStateDiffEntry> Collapse(List<BevToolsStateDiffEntry> changes)
    {
        if (changes.Count < 2)
        {
            return changes;
        }

        var sorted = changes.OrderBy(c => c.Path, StringComparer.Ordinal).ToList();
        var result = new List<BevToolsStateDiffEntry>(sorted.Count);
        for (var i = 0; i < sorted.Count; i++)
        {
            var path = sorted[i].Path;
            var next = i + 1 < sorted.Count ? sorted[i + 1].Path : null;
            var hasChild = next is not null && next.Length > path.Length && next.StartsWith(path, StringComparison.Ordinal) && (next[path.Length] is '.' or '[');
            if (!hasChild)
            {
                result.Add(sorted[i]);
            }
        }

        return result;
    }
}

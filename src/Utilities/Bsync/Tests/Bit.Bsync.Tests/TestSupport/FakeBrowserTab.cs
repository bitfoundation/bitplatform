using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.TestSupport;

/// <summary>One tab's JavaScript runtime.</summary>
internal sealed class FakeBrowserTab(FakeBrowserOrigin origin, int latency = 0, string name = "tab") : IJSRuntime
{
    /// <summary>Asked before each call; true closes the tab there: this call and every later one never returns.</summary>
    public Func<string, object?[]?, bool>? CloseAt { get; set; }

    public bool Closed { get; private set; }

    private readonly HashSet<string> _retired = [];

    private bool Closing(string method, object?[]? args) => Closed || (Closed = CloseAt?.Invoke(method, args) == true);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, default, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        if (identifier != "import") throw new NotSupportedException(identifier);
        return ValueTask.FromResult((TValue)(object)new Module(this, origin, (string)args![0]!, latency, name));
    }

    private sealed class Module(FakeBrowserTab owner, FakeBrowserOrigin origin, string path, int latency, string tab) : IJSObjectReference
    {
        private readonly Dictionary<string, byte[]> _snapshots = new();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, default, args);

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (owner.Closing(identifier, args)) await new TaskCompletionSource().Task;
            if (latency == 0)
            {
                await Task.Yield();
            }
            else
            {
                await Task.Delay(latency, cancellationToken);
            }

            object? result;
            lock (origin.Gate)
            {
                result = path switch
                {
                    _ when path.EndsWith("orchestration.js") => Orchestration(identifier, args!),
                    _ when path.EndsWith("cache-locks.js") => Locks(identifier, args!),
                    _ when path.EndsWith("blob-encryption.js") => Encryption(identifier, args!),
                    _ when path.EndsWith("blobs.js") => Blobs(identifier, args!),
                    _ => throw new NotSupportedException(path),
                };
            }

            return result is null ? default! : (TValue)result;
        }

        private object? Orchestration(string method, object?[] args)
        {
            var name = (string)args[0]!;
            if (!origin.Metadata.TryGetValue(name, out var records)) origin.Metadata[name] = records = new(StringComparer.Ordinal);
            switch (method)
            {
                case "initialize" or "release" or "requireFeatureVersion": return "true";
                case "clear": records.Clear(); return "true";
                case "read": return JsonSerializer.Serialize(records.GetValueOrDefault((string)args[1]!), Web);
                case "page":
                    var (prefix, after, limit) = ((string)args[1]!, (string?)args[2], (int)args[3]!);
                    return JsonSerializer.Serialize(records.Values.Where(r => r.Key.StartsWith(prefix, StringComparison.Ordinal) && (after is null || string.CompareOrdinal(r.Key, after) > 0)).Take(limit).ToArray(), Web);
                case "write":
                    var mutations = JsonSerializer.Deserialize<BsyncOrchestrationMutation[]>((string)args[1]!, Web)!;
                    if (mutations.Any(m => records.GetValueOrDefault(m.Key)?.Revision != m.ExpectedRevision)) return "false";
                    foreach (var m in mutations)
                    {
                        if (m.Payload is null) records.Remove(m.Key);
                        else records[m.Key] = new(m.Key, Guid.NewGuid().ToString(), m.Payload, m.ExpiresAtUnixMilliseconds);
                    }

                    return "true";
                default: throw new NotSupportedException(method);
            }
        }

        private object? Locks(string method, object?[] args)
        {
            if (method == "release")
            {
                foreach (var (key, held) in origin.Locks.ToList())
                {
                    if (held.Tokens.Remove((string)args[0]!) && held.Tokens.Count == 0) origin.Locks.Remove(key);
                }

                return null;
            }

            var exclusive = method == "tryAcquire" || (bool)args[1]!;
            var lockName = (method == "tryAcquire" ? "bsync-cache/" : "bsync-account/") + (string)args[0]!;
            var token = tab + ":" + Guid.NewGuid();
            if (origin.Locks.TryGetValue(lockName, out var current))
            {
                if (exclusive || current.Exclusive) return null;
                current.Tokens.Add(token);
                return token;
            }

            origin.Locks[lockName] = (exclusive, [token]);
            return token;
        }

        private static object? Encryption(string method, object?[] args)
        {
            var (key, input, aad) = ((byte[])args[0]!, (byte[])args[1]!, (byte[])args[2]!);
            using var aes = new AesGcm(key, 16);
            if (method == "seal")
            {
                var output = new byte[12 + input.Length + 16];
                RandomNumberGenerator.Fill(output.AsSpan(0, 12));
                aes.Encrypt(output.AsSpan(0, 12), input, output.AsSpan(12, input.Length), output.AsSpan(12 + input.Length), aad);
                return output;
            }

            var plain = new byte[input.Length - 28];
            try { aes.Decrypt(input.AsSpan(0, 12), input.AsSpan(12, plain.Length), input.AsSpan(12 + plain.Length), plain, aad); }
            catch (CryptographicException error) { throw new JSException(error.Message); }
            return plain;
        }

        private object? Blobs(string method, object?[] args)
        {
            FakeBrowserOrigin.BlobDatabase Db(string name)
            {
                if (owner._retired.Contains(name)) origin.Retired.Add(name);
                else if (origin.Retired.Contains(name)) throw new JSException("Bsync:error:VersionError: The requested version is less than the existing version.");
                return origin.Blobs.TryGetValue(name, out var db) ? db : origin.Blobs[name] = new();
            }

            string Sha() => (string)args[1]!;
            switch (method)
            {
                case "clear":
                    origin.Blobs.Remove((string)args[0]!);
                    origin.Retired.Remove((string)args[0]!);
                    owner._retired.Remove((string)args[0]!);
                    return null;
                case "retire":
                    origin.Retired.Add((string)args[0]!);
                    owner._retired.Add((string)args[0]!);
                    return true;
                case "releaseRetired": owner._retired.Remove((string)args[0]!); return null;
                case "clearRetired":
                    Db((string)args[0]!).Objects.Clear();
                    Db((string)args[0]!).Partials.Clear();
                    return true;
                case "storedBytes": { var db = Db((string)args[0]!); return db.Objects.Values.Sum(o => (long)o.Length) + db.Partials.Values.Sum(p => p.Length); }
                case "size": return Db((string)args[0]!).Objects.TryGetValue(Sha(), out var sized) ? (long)sized.Length : -1L;
                case "partialLength": return Db((string)args[0]!).Partials.TryGetValue(Sha(), out var partial) ? partial.Length : 0L;
                case "collectAbandonedImports":
                    {
                        // The script marks idle staging and removes it on a later pass at least minimumAge after the mark.
                        var db = Db((string)args[0]!);
                        long removed = 0;
                        foreach (var staging in db.Partials.Keys.Where(k => k.StartsWith("import-")).ToList())
                        {
                            if (!origin.Idle.Add((string)args[0]! + staging)) { removed += db.Partials[staging].Length; db.Partials.Remove(staging); }
                        }

                        return removed;
                    }
                case "appendPartial":
                    {
                        var db = Db((string)args[0]!);
                        var chunk = (byte[])args[2]!;
                        if (origin.BlobBytes() + chunk.Length > origin.BlobQuota) throw new JSException("Bsync:quota:The storage quota is exhausted.");
                        if (!db.Partials.TryGetValue(Sha(), out var stream)) db.Partials[Sha()] = stream = new MemoryStream();
                        stream.Write(chunk);
                        return null;
                    }

                case "openSnapshot":
                    {
                        if (!Db((string)args[0]!).Objects.TryGetValue(Sha(), out var content)) return null;
                        var id = Guid.NewGuid().ToString();
                        _snapshots[id] = content;
                        return new[] { id, content.Length.ToString() };
                    }

                case "beginPartialVerification":
                    {
                        var content = Db((string)args[0]!).Partials.TryGetValue(Sha(), out var stream) ? stream.ToArray() : [];
                        var id = Guid.NewGuid().ToString();
                        _snapshots[id] = content;
                        return new[] { id, content.Length.ToString() };
                    }

                case "readSnapshot":
                    {
                        var content = _snapshots[(string)args[0]!];
                        var offset = Convert.ToInt32(args[1]);
                        return content.AsSpan(offset, Math.Min((int)args[2]!, content.Length - offset)).ToArray();
                    }

                case "releaseSnapshot": _snapshots.Remove((string)args[0]!); return null;
                case "commitPartialVerification":
                    {
                        var db = Db((string)args[0]!);
                        var verified = (bool)args[3]!;
                        if (verified) db.Objects[Sha()] = _snapshots[(string)args[2]!];
                        db.Partials.Remove(Sha());
                        return verified;
                    }

                case "renamePartial":
                    {
                        var db = Db((string)args[0]!);
                        db.Partials.Remove((string)args[2]!);
                        if (db.Partials.Remove(Sha(), out var stream)) db.Partials[(string)args[2]!] = stream;
                        return null;
                    }

                case "discardPartial": Db((string)args[0]!).Partials.Remove(Sha()); return null;
                case "remove": Db((string)args[0]!).Objects.Remove(Sha()); return null;
                case "list": return Db((string)args[0]!).Objects.Keys.ToArray();
                default: throw new NotSupportedException(method);
            }
        }
    }

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
}

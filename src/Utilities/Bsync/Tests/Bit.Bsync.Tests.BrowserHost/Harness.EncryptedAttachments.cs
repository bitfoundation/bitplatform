using System.Text;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.BrowserHost;

/// <summary>#16054: BsyncBrowserAttachments with a key.</summary>
public static partial class Harness
{
    private static readonly byte[] AttachmentKey = [.. Enumerable.Range(0, 32).Select(i => (byte)i)];
    private static readonly byte[] OtherAttachmentKey = [.. Enumerable.Range(0, 32).Select(i => (byte)(i + 100))];

    [JSInvokable(nameof(EncryptedAttachmentChecks))]
    public static async Task<string> EncryptedAttachmentChecks(string accountName, string step)
    {
        var account = new BsyncAccountScope("tests", "browser", accountName);
        using var http = new HttpClient { BaseAddress = _baseAddress };
        const string content = "Private attachment content";
        var reference = new BsyncBlobReference("a", Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(content))), content.Length, "text/plain", "a.txt");

        async Task<string> ReadAsync(BsyncAttachments files)
        {
            await using var stream = await files.OpenAsync(reference) ?? throw new Exception("The file is not on this device.");
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            return Encoding.UTF8.GetString(buffer.ToArray());
        }

        async Task ExpectAsync(string reason, Func<Task> open)
        {
            try
            {
                await open();
            }
            catch (BsyncLocalStoreUnavailableException error) when (error.Reason == reason)
            {
                return;
            }

            throw new Exception($"Expected the reason {reason}.");
        }

        Task<BsyncAttachments> PlainAsync() => BsyncBrowserAttachments.OpenAsync(_js, account, http);
        Task<BsyncAttachments> SealedAsync(byte[] key) => BsyncBrowserAttachments.OpenEncryptedAsync(_js, account, http, key);

        switch (step)
        {
            case "plain":
                await using (var plain = await PlainAsync())
                {
                    await plain.ImportAsync(new MemoryStream(Encoding.UTF8.GetBytes(content)), "a.txt", "text/plain");
                    await ExpectAsync("blocked", () => SealedAsync(AttachmentKey));
                }

                return "ok";
            case "seal":
                await using (var files = await SealedAsync(AttachmentKey))
                {
                    if (await ReadAsync(files) != content) throw new Exception("The file was not migrated.");
                    if ((await files.Cache.GetEntryAsync(reference.Sha256)).Owners.Length != 1) throw new Exception("The file lost its pin.");
                    try { await files.ImportAsync(new MemoryStream(new byte[BsyncBrowserAttachments.MaximumEncryptedFileBytes + 1]), "b", "b"); throw new Exception("Too large a file was accepted."); }
                    catch (BsyncBlobCapacityException) { }

                    // Another opener with the same key; a wrong key, no key and a key change are refused.
                    await using (var second = await SealedAsync(AttachmentKey))
                    {
                        if (await ReadAsync(second) != content) throw new Exception("The second opener read something else.");
                    }

                    await ExpectAsync("key", () => SealedAsync(OtherAttachmentKey));
                    await ExpectAsync("key", PlainAsync);
                    await ExpectAsync("blocked", () => BsyncBrowserAttachments.RotateKeyAsync(_js, account, AttachmentKey, OtherAttachmentKey));
                }

                return "ok";
            case "rotate":
                await ExpectAsync("key", () => BsyncBrowserAttachments.RotateKeyAsync(_js, account, new byte[32], OtherAttachmentKey));

                // A change that stopped after it began: neither key opens the files until it is finished.
                await using (var metadata = await BsyncIndexedDbOrchestrationStore.OpenAsync(_js, account))
                {
                    var state = await metadata.ReadAsync("attachments-encryption") ?? throw new Exception("No state.");
                    using var other = new BsyncBrowserAttachmentKey(OtherAttachmentKey);
                    var id = state.Payload.Split('|')[2];
                    if (!await metadata.TryWriteAsync([new(state.Key, state.Revision, $"1|changing|{id}|{other.Id}")])) throw new Exception("The state was not written.");
                }

                await ExpectAsync("key", () => SealedAsync(AttachmentKey));
                await ExpectAsync("key", () => SealedAsync(OtherAttachmentKey));
                await BsyncBrowserAttachments.RotateKeyAsync(_js, account, AttachmentKey, OtherAttachmentKey);
                await BsyncBrowserAttachments.RotateKeyAsync(_js, account, AttachmentKey, OtherAttachmentKey);
                await ExpectAsync("key", () => SealedAsync(AttachmentKey));
                await using (var rotated = await SealedAsync(OtherAttachmentKey))
                {
                    if (await ReadAsync(rotated) != content) throw new Exception("The key change lost the file.");
                    if (await rotated.Cache.GetEntryAsync(reference.Sha256) is not { Owners.Length: 1 }) throw new Exception("The key change lost the pin.");
                }

                return "ok";
            case "delete":
                await BsyncBrowserAttachments.DeleteAsync(_js, account);
                await BsyncBrowserAttachments.DeleteAsync(_js, account);
                await using (var empty = await PlainAsync())
                {
                    if (await empty.IsLocalAsync(reference) || (await empty.Cache.GetEntryAsync(reference.Sha256)).Owners.Length != 0) throw new Exception("Something was left behind.");
                }

                return "ok";
            default:
                throw new ArgumentOutOfRangeException(nameof(step));
        }
    }
}

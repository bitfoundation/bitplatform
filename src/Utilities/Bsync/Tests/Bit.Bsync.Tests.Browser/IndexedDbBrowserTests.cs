using System.Text.Json;
using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Browser;

/// <summary>
/// The IndexedDB store and the WebAssembly + HTTP slice in real browser engines (Playwright's Chromium,
/// Firefox and WebKit builds; native Safari and mobile browsers are not covered).
/// </summary>
[TestClass]
// Every browser test class shares one host and one set of browsers, so they run one at a time.
[DoNotParallelize]
public sealed class IndexedDbBrowserTests
{
    private readonly BrowserFixture _fixture = BrowserFixture.Shared;

    [ClassInitialize]
    public static Task StartBrowsersAsync(TestContext context) => BrowserFixture.StartAsync();

    public static TestRows<string> Browsers() => new() { "chromium", "firefox", "webkit" };

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private async Task<(IBrowserContext Context, HarnessPage Page)> NewDeviceAsync(string browser, BrowserNewContextOptions? options = null)
    {
        var context = await (await _fixture.BrowserAsync(browser)).NewContextAsync(options);
        return (context, await HarnessPage.OpenAsync(context, _fixture.BaseAddress));
    }

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task RawBlobImportUsesBoundedHashAndSlicesAndSurvivesDeletion(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var owned = context;
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        var chunk = new byte[1024 * 1024]; Array.Fill(chunk, (byte)42);
        for (var i = 0; i < 17; i++) hash.AppendData(chunk);
        hash.AppendData(chunk, 0, 11);
        var expected = Convert.ToHexStringLower(hash.GetHashAndReset());
        await page.Page.EvaluateAsync("""
            () => {
              const digest=crypto.subtle.digest.bind(crypto.subtle), arrayBuffer=Blob.prototype.arrayBuffer, getAll=IDBObjectStore.prototype.getAll;
              crypto.subtle.digest=(algorithm,data)=>{if(data.byteLength>1048576)throw Error('whole-object hashing');return digest(algorithm,data);};
              Blob.prototype.arrayBuffer=function(){if(this.size>16*1048576)throw Error('whole-object materialization');return arrayBuffer.call(this);};
              IDBObjectStore.prototype.getAll=function(...args){if(this.name==='blobs')throw Error('whole payload inventory');return getAll.apply(this,args);};
            }
            """);
        var result = await page.CallAsync("RawStreamingBlob", Unique("raw-streaming"), expected);
        if (browser == "webkit") Assert.Contains(result, new[] { "ok", "blob-persistence-unavailable" });
        else Assert.AreEqual("ok", result);
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task FiniteCapacityLastChunkIsAdmittedByOnlyOneTabAndSurvivesClosingBoth(string browser)
    {
        var (context, first) = await NewDeviceAsync(browser);
        await using var owned = context;
        var second = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var name = Unique("last-capacity");
        Assert.AreEqual("prepared", await first.CallAsync("FiniteCapacityRace", name, -1));
        var outcomes = await Task.WhenAll(first.CallAsync("FiniteCapacityRace", name, 1), second.CallAsync("FiniteCapacityRace", name, 2));
        Assert.AreSequenceEqual(new[] { "admitted", "full" }, outcomes.Order().ToArray());
        await first.Page.CloseAsync(); await second.Page.CloseAsync();
        var reopened = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("retained", await reopened.CallAsync("FiniteCapacityRace", name, 0));
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task PackageSetReloadRetirementRevocationAndStorageLoss(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var owned = context;
        var name = Unique("package-set");
        Assert.AreEqual("ok", await page.CallAsync("PackageSetChecks", name, false));
        await page.Page.CloseAsync();
        var reopened = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await reopened.CallAsync("PackageSetChecks", name, true));
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task CapacityLedgerPreservesReplacementDuringPartialVerification(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var owned = context;
        Assert.AreEqual("ok", await page.Page.EvaluateAsync<string>("""
            async name => {
              const store=await import('./_content/Bit.Bsync.Attachments.Browser/bit-bsync-blobs.js');
              const digest=crypto.subtle.digest.bind(crypto.subtle);
              const sha=Array.from(new Uint8Array(await digest('SHA-256',new Uint8Array([1]))),b=>b.toString(16).padStart(2,'0')).join('');
              await store.appendPartial(name,sha,new Uint8Array([1]));
              let entered, resume;
              const waiting=new Promise(resolve=>entered=resolve), gate=new Promise(resolve=>resume=resolve);
              crypto.subtle.digest=async (...args)=>{entered();await gate;return digest(...args);};
              try {
                const completing=store.completePartial(name,sha).then(()=>{throw Error('stale completion accepted')},e=>{if(!e.message.includes('conflict'))throw e});
                await waiting;
                await store.discardPartial(name,sha);
                await store.appendPartial(name,sha,new Uint8Array([2]));
                resume(); await completing;
                if(await store.partialLength(name,sha)!==1 || await store.storedBytes(name)!==1 || await store.size(name,sha)!==-1)
                  throw Error('replacement progress lost or stale object published');
              } finally { resume();crypto.subtle.digest=digest;await store.clear(name); }
              return 'ok';
            }
            """, Unique("capacity-race")));
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task CapacityLedgerUpgradesResumesReconciliationAndAvoidsInventoryReads(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var owned = context;
        Assert.AreEqual("ok", await page.Page.EvaluateAsync<string>("""
            async name => {
              const req = r => new Promise((resolve,reject) => { r.onsuccess=()=>resolve(r.result); r.onerror=()=>reject(r.error); });
              const opening=indexedDB.open('bsync-blobs-'+name,1);
              opening.onupgradeneeded=()=>opening.result.createObjectStore('blobs');
              const old=await req(opening);
              const tx=old.transaction('blobs','readwrite');
              for(let i=0;i<150;i++) tx.objectStore('blobs').put(new Uint8Array(32).buffer,['object',String(i).padStart(3,'0')]);
              await new Promise((resolve,reject)=>{tx.oncomplete=resolve;tx.onabort=()=>reject(tx.error)}); old.close();
              const store=await import('./_content/Bit.Bsync.Attachments.Browser/bit-bsync-blobs.js');
              if(await store.storedBytes(name)!==4800) throw Error('upgrade lost bytes');
              let scans=0;
              const cursor=IDBObjectStore.prototype.openCursor;
              IDBObjectStore.prototype.openCursor=function(...args){ if(this.name==='blobs')scans++; return cursor.apply(this,args); };
              try {
                await Promise.all([store.appendPartial(name,'part',new Uint8Array(28)),store.appendPartial(name,'part',new Uint8Array(29))]);
                if(await store.storedBytes(name)!==4857) throw Error('racing appends lost accounting');
                if(scans!==0) throw Error('steady-state payload inventory scan');
              } finally { IDBObjectStore.prototype.openCursor=cursor; }
              if(await store.reconcileCapacity(name,1,true)) throw Error('expected pending page');
              try { await store.appendPartial(name,'blocked',new Uint8Array(1)); throw Error('write admitted during reconciliation'); }
              catch(e) { if(!e.message.includes('accounting-uncertain'))throw e; }
              // Import another module instance to model a new realm resuming durable reconciliation.
              const reopened=await import('./_content/Bit.Bsync.Attachments.Browser/bit-bsync-blobs.js?reopened='+name);
              if(await reopened.storedBytes(name)!==4857) throw Error('resume under/double charged');
              await reopened.discardPartial(name,'part');
              await reopened.remove(name,'000');
              if(await reopened.storedBytes(name)!==4768) throw Error('delete accounting');
              try { const legacy=await req(indexedDB.open('bsync-blobs-'+name,1));legacy.close();throw Error('legacy writer admitted'); }
              catch(e) { if(e.name!=='VersionError')throw e; }
              // Close the second connection before deleting through the first module.
              await reopened.clear(name);
              return 'ok';
            }
            """, Unique("capacity-ledger")));
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task ChunkedEncryptionResumesLargeObjectsAndProtectsAtomicPayloads(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var account = Unique("chunked-v2");
        var storageKey = await page.CallAsync("ChunkedChecks", account, false);
        Assert.AreEqual("pending", await page.CallAsync("ChunkScrubReloadChecks", account, false));
        var publishedProvider = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "orchestration-0.4.0.js"));
        Assert.AreEqual("VersionError", await page.Page.EvaluateAsync<string>("""
            async ([source, name]) => {
                const url = URL.createObjectURL(new Blob([source], {type:'text/javascript'}));
                try {
                    const old = await import(url);
                    try { await old.initialize('bsync-orchestration-' + name); return 'unexpected-open'; }
                    catch (error) { return error.name; }
                } finally { URL.revokeObjectURL(url); }
            }
            """, new[] { publishedProvider, storageKey }));
        await page.Page.CloseAsync();
        var reopened = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await reopened.CallAsync("ChunkScrubReloadChecks", account, true));
        Assert.AreEqual("ok", await reopened.CallAsync("ChunkedChecks", account, true));
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task PackageAutomaticallyRepairsDamageAfterReloadWithStableReaders(string browser)
    {
        foreach (var length in new[] { -1, 1, 4 })
        {
            var (context, page) = await NewDeviceAsync(browser);
            await using var _ = context;
            var name = Unique("automatic-repair");
            var identity = (await page.CallAsync("AutomaticRepairChecks", name, false))!.Split('/');
            await page.Page.EvaluateAsync("""
                ([name, hash, length]) => new Promise((resolve, reject) => {
                    const open = indexedDB.open('bsync-blobs-' + name);
                    open.onerror = () => reject(open.error);
                    open.onsuccess = () => {
                        const db = open.result;
                        const tx = db.transaction('blobs', 'readwrite');
                        const store = tx.objectStore('blobs');
                        if (length < 0) store.delete(['object', hash]);
                        else store.put(new Uint8Array(length).fill(9).buffer, ['object', hash]);
                        tx.oncomplete = () => { db.close(); resolve(); };
                        tx.onerror = () => reject(tx.error);
                    };
                })
                """, new object[] { identity[0], identity[1], length });
            await page.Page.CloseAsync();
            var reopened = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
            Assert.AreEqual("ok", await reopened.CallAsync("AutomaticRepairChecks", name, true));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task Published020StorePreservesPreparedWorkAndUnknownFields(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var name = Unique("published-020");
        var fixtureJson = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "indexeddb-0.2.0.json"));
        var records = await page.Page.EvaluateAsync<string>("""
            async ([name, json]) => {
                const fixture = JSON.parse(json);
                const db = await new Promise((resolve, reject) => {
                    const request = indexedDB.open(name, fixture.schema);
                    request.onupgradeneeded = () => {
                        for (const source of fixture.stores) {
                            const store = request.result.createObjectStore(source.name, { keyPath: source.keyPath, autoIncrement: source.autoIncrement });
                            for (const index of source.indexes) store.createIndex(index.name, index.keyPath, { unique: index.unique, multiEntry: index.multiEntry });
                            for (const value of source.values) store.put(value);
                        }
                    };
                    request.onsuccess = () => resolve(request.result);
                    request.onerror = () => reject(request.error);
                });
                db.close();
                return JSON.stringify(fixture.stores.find(store => store.name === 'records').values);
            }
            """, new[] { name, fixtureJson });
        Assert.AreEqual("ok", await page.CallAsync("PublishedMigration", name, records));
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task EncryptedBlobPartialsSurviveReloadAndRotateWithoutPlaintextStorage(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var account = Unique("encrypted-blobs");
        Assert.AreEqual("ok", await page.CallAsync("EncryptedBlobChecks", account, false));
        await page.Page.CloseAsync();
        var reopened = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await reopened.CallAsync("EncryptedBlobChecks", account, true));
    }

    [TestMethod(DisplayName = "#16054: attachments opened with a key are encrypted in place, tell a wrong key, change it, and are deleted without it")]
    [DynamicData(nameof(Browsers))]
    public async Task AttachmentsAreEncryptedWithAKey(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var account = Unique("encrypted-attachments");
        Assert.AreEqual("ok", await page.CallAsync("EncryptedAttachmentChecks", account, "plain"));
        Assert.IsTrue(await StoredAsync("Private attachment"), "The search finds plain content.");
        Assert.AreEqual("ok", await page.CallAsync("EncryptedAttachmentChecks", account, "seal"));
        Assert.IsFalse(await StoredAsync("Private attachment"), "Plain content is left in IndexedDB.");
        Assert.IsTrue(await page.Page.EvaluateAsync<bool>("""
            async () => {
              // What a build from before encrypted attachments does with the plain store.
              const plain = (await indexedDB.databases()).map(d => d.name).filter(n => n.startsWith('bsync-blobs-bsync-blobs-'));
              const refused = name => new Promise(ok => {
                const r = indexedDB.open(name, 3);
                r.onsuccess = () => { r.result.close(); ok(false); };
                r.onerror = () => ok(r.error.name === 'VersionError');
              });
              return plain.length === 1 && await refused(plain[0]);
            }
            """), "An older build can still write to the plain store.");
        await page.Page.CloseAsync();
        page = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await page.CallAsync("EncryptedAttachmentChecks", account, "rotate"));
        Assert.AreEqual("ok", await page.CallAsync("EncryptedAttachmentChecks", account, "delete"));

        // Looks into every value of every blob store, in Blobs and byte arrays alike.
        Task<bool> StoredAsync(string text) => page.Page.EvaluateAsync<bool>("""
            async text => {
              const done = r => new Promise((ok, fail) => { r.onsuccess = () => ok(r.result); r.onerror = () => fail(r.error); });
              const has = async v => {
                if (v instanceof Blob) v = await v.arrayBuffer();
                if (v instanceof ArrayBuffer || ArrayBuffer.isView(v)) return new TextDecoder('latin1').decode(v).includes(text);
                if (typeof v === 'string') return v.includes(text);
                if (v && typeof v === 'object') for (const x of Object.values(v)) if (await has(x)) return true;
                return false;
              };
              for (const { name } of await indexedDB.databases()) {
                const db = await done(indexedDB.open(name));
                try {
                  for (const store of db.objectStoreNames)
                    for (const value of await done(db.transaction(store).objectStore(store).getAll())) if (await has(value)) return true;
                } finally { db.close(); }
              }
              return false;
            }
            """, text);
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task BlobEncryptionInteroperatesWithNativeAesGcm(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var crypto = new BsyncPlatformBlobEncryption();
        var key = Enumerable.Repeat((byte)7, 32).ToArray();
        var aad = new byte[] { 1, 2, 3 }; var bytes = new byte[] { 4, 5, 6, 7 };
        var encrypted = await crypto.SealAsync(key, bytes, aad);
        var result = await page.CallAsync("BlobCryptoInterop", Convert.ToBase64String(encrypted));
        Assert.AreSequenceEqual(bytes, await crypto.OpenAsync(key, Convert.FromBase64String(result), aad));
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task SharedAccountReadersExcludeDeletionUntilAllTabsClose(string browser)
    {
        var (context, first) = await NewDeviceAsync(browser);
        await using var _ = context;
        var second = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var deleter = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var account = Unique("account-lifetime");
        Assert.AreEqual("acquired", await first.CallAsync("AccountResourceCheck", account, false, true));
        Assert.AreEqual("acquired", await second.CallAsync("AccountResourceCheck", account, false, true));
        Assert.AreEqual("blocked", await deleter.CallAsync("AccountResourceCheck", account, true, false));
        await first.Page.CloseAsync();
        Assert.AreEqual("blocked", await deleter.CallAsync("AccountResourceCheck", account, true, false));
        await second.Page.CloseAsync();
        // Tab closure and the browser lock-manager's release are separate asynchronous boundaries.
        // Probe actual ownership; never infer it from elapsed time or forcibly remove another holder.
        await WaitForProbeAsync(() => deleter.CallAsync("AccountResourceCheck", account, true, true), "acquired");
        var later = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("blocked", await later.CallAsync("AccountResourceCheck", account, false, false));
        await deleter.Page.CloseAsync();
        await WaitForProbeAsync(() => later.CallAsync("AccountResourceCheck", account, false, false), "acquired");
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task DeadTabReaderPinsAreReclaimedWhileLiveReadersAndDurableWorkRemainProtected(string browser)
    {
        var (context, first) = await NewDeviceAsync(browser);
        await using var _ = context;
        var second = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var account = Unique("reader-recovery");
        Assert.AreEqual("held", await first.CallAsync("ReaderRecoveryChecks", account, true));
        Assert.AreEqual("2", await second.CallAsync("ReaderRecoveryChecks", account, false));
        await first.Page.CloseAsync();
        await WaitForProbeAsync(() => second.CallAsync("ReaderRecoveryChecks", account, false), "0");
    }

    private static async Task WaitForProbeAsync(Func<Task<string>> probe, string expected)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (await probe().WaitAsync(deadline.Token) != expected)
            await Task.Delay(25, deadline.Token);
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task ReadModelRebuildSurvivesReloadAndKeepsPriorGeneration(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var name = Unique("read-model");
        Assert.AreEqual("ok", await page.CallAsync("ReadModelChecks", name, false));
        await page.Page.CloseAsync();
        var reopened = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await reopened.CallAsync("ReadModelChecks", name, true));
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task OrchestrationMetadataSurvivesReload(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var name = Unique("orchestration");
        Assert.AreEqual("ok", await page.CallAsync("OrchestrationChecks", name, false));
        var reopened = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await reopened.CallAsync("OrchestrationChecks", name, true));
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task CorruptBlobCanBeReimportedAfterReloadWithoutLosingPendingPins(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var name = Unique("cache-repair");
        var identity = (await page.CallAsync("CacheRepairChecks", name, false))!.Split('/');
        await page.Page.EvaluateAsync("""
            ([name, hash]) => new Promise((resolve, reject) => {
                const open = indexedDB.open('bsync-blobs-' + name);
                open.onerror = () => reject(open.error);
                open.onsuccess = () => {
                    const db = open.result;
                    const tx = db.transaction('blobs', 'readwrite', { durability: 'strict' });
                    tx.objectStore('blobs').put(new Uint8Array([9, 9, 9, 9]).buffer, ['object', hash]);
                    tx.oncomplete = () => { db.close(); resolve(); };
                    tx.onabort = () => { db.close(); reject(tx.error); };
                };
            })
            """, identity);
        await page.Page.CloseAsync();
        var reopened = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await reopened.CallAsync("CacheRepairChecks", name, true));
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task PreparedPackageSurvivesReloadAndKeepsReaderRevision(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var name = Unique("packages");
        Assert.AreEqual("ok", await page.CallAsync("PackageChecks", name, false));
        var reopened = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await reopened.CallAsync("PackageChecks", name, true));
    }

    [TestMethod(DisplayName = "Records the browser engine version under test")]
    [DynamicData(nameof(Browsers))]
    public async Task EngineVersion(string browser)
    {
        var version = (await _fixture.BrowserAsync(browser)).Version;
        Assert.IsFalse(string.IsNullOrEmpty(version));
        Console.WriteLine($"BROWSER-VERSION {browser} {version}");
    }

    [TestMethod]
    [DynamicData(nameof(Browsers))]
    public async Task ManagedCacheLockExcludesAnotherTabAndReleasesOnTabTermination(string browser)
    {
        var (context, first) = await NewDeviceAsync(browser);
        await using var _ = context;
        var second = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var account = Unique("cache-lock");
        Assert.AreEqual("acquired", await first.CallAsync("CacheLockCheck", account, true));
        Assert.AreEqual("blocked", await second.CallAsync("CacheLockCheck", account, false));
        await first.Page.CloseAsync();
        Assert.AreEqual("acquired", await second.CallAsync("CacheLockCheck", account, false));
    }

    [TestMethod(DisplayName = "E3: Bit.Bsync.Blazor reports the browser's storage estimate and persistence for any replica, without a prompt")]
    [DynamicData(nameof(Browsers))]
    public async Task BrowserStorageIsReportedForAnyReplica(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        var result = await page.CallAsync("BrowserStorageCheck");

        Assert.AreEqual("estimate:estimate", result);
    }

    [TestMethod(DisplayName = "T41-T45 I01-I03 I12: IndexedDB passes the shared store conformance cases")]
    [DynamicData(nameof(Browsers))]
    public async Task StoreConformance(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        var json = await page.CallAsync("RunStoreConformance", Unique("conformance"), false);
        var results = JsonSerializer.Deserialize<List<CaseResult>>(json, Web)!;

        Assert.AreEqual(BsyncLocalStoreConformance.Cases.Count + BsyncLocalStoreIndexConformance.Cases.Count, results.Count);
        AssertEx.All(results, r => Assert.IsTrue(r.Passed, $"{r.Name}: {r.Error}"));
    }

    [TestMethod(DisplayName = "ADR-016: an encrypted IndexedDB replica passes the shared store and index conformance cases")]
    [DynamicData(nameof(Browsers))]
    public async Task EncryptedStoreConformance(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        var json = await page.CallAsync("RunStoreConformance", Unique("encrypted"), true);
        var results = JsonSerializer.Deserialize<List<CaseResult>>(json, Web)!;

        Assert.AreEqual(BsyncLocalStoreConformance.Cases.Count + BsyncLocalStoreIndexConformance.Cases.Count, results.Count);
        AssertEx.All(results, r => Assert.IsTrue(r.Passed, $"{r.Name}: {r.Error}"));
    }

    [TestMethod(DisplayName = "ADR-016: IndexedDB stores documents sealed (AES-GCM); a missing or wrong key is refused, never treated as an empty replica")]
    [DynamicData(nameof(Browsers))]
    public async Task EncryptionAtRest(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var database = Unique("sealed");

        var steps = (await page.CallAsync("RunEncryptionChecks", database)).Split(" ;; ");
        var raw = await page.Page.EvaluateAsync<string>(
            """
            name => new Promise((resolve, reject) => {
              const open = indexedDB.open(name);
              open.onerror = () => reject(open.error);
              open.onsuccess = () => {
                const all = open.result.transaction("records").objectStore("records").getAll();
                all.onsuccess = () => { open.result.close(); resolve(JSON.stringify(all.result)); };
              };
            })
            """,
            database);

        Assert.AreSequenceEqual(["none:key", "wrong:key", "right:secret-title-0123456789"], steps);
        Assert.Contains("enc1:", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-title", raw, StringComparison.Ordinal);
    }

    [TestMethod(DisplayName = "F1: the browser blob store reads back imported content, refuses a corrupted transfer, continues a transfer after a reload, and wipes")]
    [DynamicData(nameof(Browsers))]
    public async Task BrowserBlobStore(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var name = Unique("blobs");

        var checks = (await page.CallAsync("RunBlobChecks", name)).Split(" ;; ");
        var sha = await page.CallAsync("BlobFirstHalf", name + "-resume");
        await page.Page.ReloadAsync();
        await page.Page.WaitForFunctionAsync("() => window.bsyncReady === true", null, new PageWaitForFunctionOptions { Timeout = 60_000 });
        var resumed = (await page.CallAsync("BlobSecondHalf", name + "-resume", sha)).Split(" ;; ");

        Assert.AreSequenceEqual(["import:True", "corrupt:False|True|0", "list:True", "wiped:0"], checks);
        Assert.AreSequenceEqual(["kept:1048576", "completed:True", $"size:{2 * 1024 * 1024}"], resumed);
    }

    [TestMethod(DisplayName = "P10: IndexedDB stores a base and an observed copy equal to the current document once (schema 5)")]
    [DynamicData(nameof(Browsers))]
    public async Task SameAsCurrentDocumentsAreStoredOnce(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var database = Unique("p10");

        var read = await page.CallAsync("SameAsCurrentRecord", database);
        var stored = await page.Page.EvaluateAsync<string>("""
            async name => {
              const db = await new Promise((resolve, reject) => { const r = indexedDB.open(name); r.onsuccess = () => resolve(r.result); r.onerror = () => reject(r.error); });
              const record = await new Promise((resolve, reject) => { const r = db.transaction('records').objectStore('records').get(['p10', 'd1']); r.onsuccess = () => resolve(r.result); r.onerror = () => reject(r.error); });
              db.close();
              return `${db.version}|${record.base ?? 'none'}|${record.baseSame}|${record.observed ?? 'none'}|${record.observedSame}`;
            }
            """, database);

        Assert.AreEqual("same|same|same|True", read);
        Assert.AreEqual("6|none|true|none|true", stored);
    }

    [TestMethod(DisplayName = "P10: a local write and the pending count that follows it cost one interop call; a record another tab changed costs one more")]
    [DynamicData(nameof(Browsers))]
    public async Task LocalWriteIsOneInteropCall(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        var calls = await page.CallAsync("LocalWriteCalls", Unique("p10calls"));

        Assert.AreEqual("commit=1|commit=1|commit+commit=1|three", calls);
    }

    [TestMethod(DisplayName = "P9: a full scan and a first page of 2 KB documents stay within the browser budgets")]
    [DynamicData(nameof(Browsers))]
    public async Task ScanAndFirstPageWithinBudget(string browser)
    {
        // BSYNC_BROWSER_SCAN raises the count (100000 for the published numbers); the default keeps the suite fast.
        // Playwright's WebKit on Windows is an order of magnitude slower than Safari even at 100 documents, so it runs a
        // small correctness pass without budgets; native Safari is qualified separately (E6).
        var webkit = browser == "webkit";
        var count = webkit ? 200 : int.TryParse(Environment.GetEnvironmentVariable("BSYNC_BROWSER_SCAN"), out var configured) ? configured : 10_000;
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var database = Unique("p9scan");
        for (var from = 0; from < count; from += 2_000)
        {
            Assert.AreEqual("ok", await page.CallAsync("ScanSeed", database, from, Math.Min(2_000, count - from), 2048));
        }

        var measured = (await page.CallAsync("ScanMeasure", database)).Split('|').Select(int.Parse).ToArray();
        Console.WriteLine($"P9 {browser}: {measured[0]} documents, full scan {measured[1]} ms, first page {measured[2]} ms");

        Assert.AreEqual((count, 50), (measured[0], measured[3]));
        if (!webkit)
        {
            // Budgets (docs/guide.md, browser budgets): a full scan within 0.1 ms per document plus 2 s, a first page within 250 ms.
            Assert.IsTrue(measured[1] <= count / 10 + 2_000, $"Full scan of {count} documents took {measured[1]} ms.");
            Assert.IsTrue(measured[2] <= 250, $"The first page took {measured[2]} ms.");
        }
    }

    [TestMethod(DisplayName = "P14: the orchestration store keeps one connection per database instead of opening it for every call")]
    [DynamicData(nameof(Browsers))]
    public async Task OrchestrationStoreReusesItsConnection(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        await page.Page.EvaluateAsync("""
            () => {
              window.__orchestrationOpens = 0;
              const open = IDBFactory.prototype.open;
              IDBFactory.prototype.open = function (name, ...rest) {
                if (String(name).startsWith('bsync-orchestration-')) window.__orchestrationOpens++;
                return open.call(this, name, ...rest);
              };
            }
            """);

        var result = await page.CallAsync("OrchestrationRoundTrips", Unique("orchestration"), 25);
        var opens = await page.Page.EvaluateAsync<int>("() => window.__orchestrationOpens");

        Assert.AreEqual(("ok", 1), (result, opens));
    }

    [TestMethod(DisplayName = "E1: tabs sharing a replica hear each other's changes and sync requests over a BroadcastChannel, never their own")]
    [DynamicData(nameof(Browsers))]
    public async Task PeerChannelConnectsTabs(string browser)
    {
        var (context, first) = await NewDeviceAsync(browser);
        await using var _ = context;
        var second = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var name = Unique("peers");

        Assert.AreEqual("open", await first.CallAsync("PeerOpen", name));
        Assert.AreEqual("open", await second.CallAsync("PeerOpen", name));
        await first.CallAsync("PeerPost", 0, "a,b");
        var heard = await second.CallAsync("PeerReceived", 5000);
        var own = await first.CallAsync("PeerReceived", 300);
        await second.CallAsync("PeerPost", 1, "");
        var requested = await first.CallAsync("PeerReceived", 5000);

        Assert.AreEqual(("Changed:a,b", "", "SyncRequested:"), (heard, own, requested));
    }

    [TestMethod(DisplayName = "B6: the browser blob store removes import staging a crash left behind, and keeps live staging and partials")]
    [DynamicData(nameof(Browsers))]
    public async Task AbandonedImportStagingIsCollected(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        var result = await page.CallAsync("CollectStagingChecks", Unique("staging"));

        // First pass only marks; the second removes the 300 abandoned bytes. Stored bytes fell by 250 because the live
        // staging grew by 50 in between.
        Assert.AreEqual("0;300;250;0|250|100", result);
    }

    [TestMethod(DisplayName = "D4 C5: IndexedDB purges tombstones and counts issues in the database, without reading a document")]
    [DynamicData(nameof(Browsers))]
    public async Task TombstonePurgeAndIssueCountReadNoDocument(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var database = Unique("purge");

        Assert.AreEqual("seeded", await page.CallAsync("TombstonePurgeChecks", database, true));

        // Every stored document becomes unreadable: a purge or count that read the documents into .NET would fail.
        var damaged = await page.Page.EvaluateAsync<int>(
            """
            async name => {
              const done = r => new Promise((ok, fail) => { r.onsuccess = () => ok(r.result); r.onerror = () => fail(r.error); });
              const db = await done(indexedDB.open(name));
              const records = db.transaction("records", "readwrite").objectStore("records");
              let count = 0;
              for (const record of await done(records.getAll())) {
                for (const field of ["current", "base", "pendingPayload", "observed", "conflictServer", "conflictLocal", "conflictBase"]) {
                  if (typeof record[field] === "string") record[field] = "{damaged";
                }
                await done(records.put(record));
                count++;
              }
              db.close();
              return count;
            }
            """,
            database);
        Assert.AreEqual(4, damaged);

        try
        {
            // The tombstone goes; one conflict and one rejection are counted; three live records remain.
            Assert.AreEqual("1|1,1,0|3", await page.CallAsync("TombstonePurgeChecks", database, false));
        }
        finally
        {
            await page.Page.EvaluateAsync("name => new Promise(ok => { const r = indexedDB.deleteDatabase(name); r.onsuccess = r.onerror = r.onblocked = () => ok(); })", database);
        }
    }

    [TestMethod(DisplayName = "D4: IndexedDB purges tombstones in bounded readwrite transactions, never one over the whole collection")]
    [DynamicData(nameof(Browsers))]
    public async Task TombstonePurgeRunsInPages(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var database = Unique("purge-pages");

        Assert.AreEqual("seeded", await page.CallAsync("TombstonePurgePages", database, 1200, true));

        // Count the readwrite transactions over the records store that the purge opens.
        await page.Page.EvaluateAsync(
            """
            () => {
              const original = IDBDatabase.prototype.transaction;
              window.__bsyncRecordWrites = 0;
              IDBDatabase.prototype.transaction = function (stores, mode, options) {
                const names = Array.isArray(stores) ? stores : [stores];
                if (mode === "readwrite" && names.includes("records")) window.__bsyncRecordWrites++;
                return original.call(this, stores, mode, options);
              };
            }
            """);
        try
        {
            // 1,203 records in pages of 500: three transactions. Dirty and newer tombstones and the live record stay.
            Assert.AreEqual("1200|1|t-dirty,t-newer", await page.CallAsync("TombstonePurgePages", database, 0, false));
            Assert.AreEqual(3, await page.Page.EvaluateAsync<int>("() => window.__bsyncRecordWrites"));
        }
        finally
        {
            await page.Page.EvaluateAsync("name => new Promise(ok => { const r = indexedDB.deleteDatabase(name); r.onsuccess = r.onerror = r.onblocked = () => ok(); })", database);
        }
    }

    [TestMethod(DisplayName = "ADR-018: IndexedDB keeps and uses index keys, falls back when another writer makes them unusable, and rebuilds on the next open")]
    [DynamicData(nameof(Browsers))]
    public async Task IndexLifecycle(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var signature = BsyncLocalStoreIndexing.Signature(BsyncLocalStoreIndexConformance.Indexes);

        var steps = (await page.CallAsync("RunIndexLifecycle", Unique("index"))).Split(" ;; ");

        Assert.AreSequenceEqual(
            [
                $"rebuilt:{signature}|b,a",
                $"maintained:{signature}|c,b,a|3",
                "invalidated:!|c,d,b,a",
                $"reopened:{signature}|c,d,b,a",
            ],
            steps);
    }

    [TestMethod(DisplayName = "T51 T52 I01 I13 I20: offline edits survive a reload, upload on reconnect and reach another device")]
    [DynamicData(nameof(Browsers))]
    public async Task OfflineEditsSurviveReloadAndConverge(string browser)
    {
        _fixture.Authority.Reset();
        var database = Unique("account");
        var (laptop, page) = await NewDeviceAsync(browser);
        await using var _ = laptop;
        Assert.AreEqual("ok", await page.CallAsync("OpenReplica", database, "laptop"));
        await page.SyncAsync();

        await laptop.SetOfflineAsync(true);
        Assert.AreEqual("1", await page.CallAsync("Write", "n1", "written offline"));
        Assert.AreEqual("1", await page.CallAsync("Write", "n2", "also offline"));
        Assert.AreEqual("error:transport:unavailable", await page.CallAsync("Sync"));

        // Close the tab; reopen once the network is back (the app itself is not cached offline here).
        await page.Page.CloseAsync();
        await laptop.SetOfflineAsync(false);
        page = await HarnessPage.OpenAsync(laptop, _fixture.BaseAddress);
        Assert.AreEqual("ok", await page.CallAsync("OpenReplica", database, "laptop"));
        var reopened = await page.QueryAsync();
        Assert.AreSequenceEqual(["n1", "n2"], reopened.Select(d => d.Id));
        AssertEx.All(reopened, d => Assert.IsTrue(d.Dirty));

        var pushed = await page.SyncAsync();
        Assert.AreEqual(2, pushed.Pushed);
        Assert.IsTrue(pushed.Complete);

        var (phone, other) = await NewDeviceAsync(browser);
        await using var __ = phone;
        Assert.AreEqual("ok", await other.CallAsync("OpenReplica", database, "phone"));
        await other.SyncAsync();
        Assert.AreEqual("1", await other.CallAsync("Write", "n1", "edited on phone"));
        Assert.AreEqual("2", await page.CallAsync("Delete", "n2"));

        for (var i = 0; i < 2; i++)
        {
            await page.SyncAsync();
            await other.SyncAsync();
        }

        var laptopView = await page.QueryAsync();
        Assert.AreSequenceEqual(laptopView, await other.QueryAsync());
        Assert.AreEqual("edited on phone", laptopView.Single(d => d.Id == "n1").Title);
        Assert.IsTrue(laptopView.Single(d => d.Id == "n2").Deleted);
        AssertEx.All(laptopView, d => Assert.IsFalse(d.Dirty));
    }

    [TestMethod(DisplayName = "T41 I02: an acknowledgement in one tab never cleans a newer edit made in another tab")]
    [DynamicData(nameof(Browsers))]
    public async Task TabsDoNotAcknowledgeEachOthersEdits(string browser)
    {
        _fixture.Authority.Reset();
        var database = Unique("tabs");
        var (context, first) = await NewDeviceAsync(browser);
        await using var _ = context;
        var second = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await first.CallAsync("OpenReplica", database, "tab-1"));
        Assert.AreEqual("ok", await second.CallAsync("OpenReplica", database, "tab-2"));

        await first.CallAsync("Write", "t1", "v1");
        _fixture.Authority.PushDelay = TimeSpan.FromSeconds(2);
        try
        {
            var inFlight = first.SyncAsync();
            await Task.Delay(700);
            Assert.AreEqual("2", await second.CallAsync("Write", "t1", "v2"));
            await inFlight;
        }
        finally
        {
            _fixture.Authority.PushDelay = TimeSpan.Zero;
        }

        // Tab 1's acknowledgement of v1 must neither overwrite v2 nor mark it clean; its sync run then
        // pushes v2 from the shared store (the queue is drained in the same run).
        Assert.AreEqual("v2", (await second.QueryAsync()).Single().Title);
        await second.SyncAsync();
        Assert.AreEqual("v2", _fixture.Authority.Server.Snapshot().Single().Title);
        Assert.AreEqual(2, _fixture.Authority.Server.ReceiptCount);
        var final = (await first.QueryAsync()).Single();
        Assert.AreEqual("v2", final.Title);
        Assert.IsFalse(final.Dirty);
    }

    [TestMethod(DisplayName = "T41 I02: concurrent writes from two tabs to one record never lose or duplicate a revision")]
    [DynamicData(nameof(Browsers))]
    public async Task ConcurrentTabsSerializeWrites(string browser)
    {
        var database = Unique("contention");
        var (context, first) = await NewDeviceAsync(browser);
        await using var _ = context;
        var second = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await first.CallAsync("OpenReplica", database, "tab-1"));
        Assert.AreEqual("ok", await second.CallAsync("OpenReplica", database, "tab-2"));

        async Task<List<string>> WriteMany(HarnessPage page, string tab)
        {
            var revisions = new List<string>();
            for (var i = 0; i < 20; i++)
            {
                revisions.Add(await page.CallAsync("Write", "shared", $"{tab}-{i}"));
            }

            return revisions;
        }

        var results = await Task.WhenAll(WriteMany(first, "a"), WriteMany(second, "b"));
        var revisions = results.SelectMany(r => r).Select(long.Parse).Order().ToList();

        Assert.AreSequenceEqual(Enumerable.Range(1, 40).Select(i => (long)i), revisions);
    }

    [TestMethod(DisplayName = "T42: the replication lease is exclusive and is released when the owning tab closes")]
    [DynamicData(nameof(Browsers))]
    public async Task LeaseIsExclusive(string browser)
    {
        var name = Unique("lease");
        var (context, owner) = await NewDeviceAsync(browser);
        await using var _ = context;
        var follower = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);

        Assert.AreEqual("acquired", await owner.CallAsync("TryLease", name));
        Assert.AreEqual("busy", await follower.CallAsync("TryLease", name));

        await owner.Page.CloseAsync();
        var acquired = false;
        for (var attempt = 0; attempt < 50 && !acquired; attempt++)
        {
            acquired = await follower.CallAsync("TryLease", name) == "acquired";
            if (!acquired)
            {
                await Task.Delay(100);
            }
        }

        Assert.IsTrue(acquired);
    }

    [TestMethod(DisplayName = "A7: cancelling a lease request while the browser grants it leaves the lease free for another tab")]
    [DynamicData(nameof(Browsers))]
    public async Task CancelledLeaseIsNotLeaked(string browser)
    {
        var name = Unique("lease-cancel");
        var context = await (await _fixture.BrowserAsync(browser)).NewContextAsync();
        await using var _ = context;
        // The browser grants locks 300 ms late, so the cancellation always lands while the grant is pending.
        await context.AddInitScriptAsync(
            """
            const original = LockManager.prototype.request;
            LockManager.prototype.request = function (...args) {
              return new Promise(resolve => setTimeout(resolve, 300)).then(() => original.apply(this, args));
            };
            """);
        var owner = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var other = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("acquired", await owner.CallAsync("TryLease", Unique("warm-up"))); // module imported: the request reaches the browser

        Assert.AreEqual("cancelled", await owner.CallAsync("TryLeaseCancelled", name));
        await Task.Delay(1000); // a leaked grant would have happened by now

        Assert.AreEqual("acquired", await other.CallAsync("TryLease", name));
    }

    [TestMethod(DisplayName = "A7: a refused Web Locks request fails explicitly instead of never settling")]
    [DynamicData(nameof(Browsers))]
    public async Task RefusedLeaseRequestSettles(string browser)
    {
        var context = await (await _fixture.BrowserAsync(browser)).NewContextAsync();
        await using var _ = context;
        await context.AddInitScriptAsync("LockManager.prototype.request = function () { return Promise.reject(new DOMException('denied', 'SecurityError')); };");
        var page = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);

        Assert.AreEqual("error:store:unavailable", await page.CallAsync("TryLease", Unique("refused")));
    }

    private static Task<string> RawRecordsAsync(HarnessPage page, string database) => page.Page.EvaluateAsync<string>(
        """
        name => new Promise((resolve, reject) => {
          const open = indexedDB.open(name);
          open.onerror = () => reject(open.error);
          open.onsuccess = () => {
            const all = open.result.transaction("records").objectStore("records").getAll();
            all.onsuccess = () => { open.result.close(); resolve(JSON.stringify(all.result)); };
          };
        })
        """,
        database);

    [TestMethod(DisplayName = "A8: a plain value put into an encrypted IndexedDB replica outside the application is refused")]
    [DynamicData(nameof(Browsers))]
    public async Task ForgedPlainValueIsRefused(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var database = Unique("forged");
        Assert.AreEqual("ok", await page.CallAsync("WriteSealed", database, "key", "n1", "sealed-title"));

        // A copy of the sealed record under another id, its document replaced by plain JSON.
        Assert.AreEqual("ok", await page.Page.EvaluateAsync<string>(
            """
            name => new Promise((resolve, reject) => {
              const open = indexedDB.open(name);
              open.onerror = () => reject(open.error);
              open.onsuccess = () => {
                const tx = open.result.transaction("records", "readwrite");
                const store = tx.objectStore("records");
                const get = store.get(["conformance", "n1"]);
                get.onsuccess = () => {
                  const forged = { ...get.result, id: "n2", current: JSON.stringify({ id: "n2", title: "forged" }) };
                  delete forged.base;
                  store.put(forged);
                };
                tx.oncomplete = () => { open.result.close(); resolve("ok"); };
                tx.onabort = () => reject(tx.error);
              };
            })
            """,
            database));

        Assert.AreEqual("sealed-title", await page.CallAsync("ReadSealed", database, "key", "n1"));
        Assert.AreEqual("error:store:key", await page.CallAsync("ReadSealed", database, "key", "n2"));
    }

    [TestMethod(DisplayName = "A8: opening a plain IndexedDB replica with a key seals its existing documents in place")]
    [DynamicData(nameof(Browsers))]
    public async Task PlainReplicaIsSealedOnFirstKeyedOpen(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var database = Unique("seal-existing");
        Assert.AreEqual("ok", await page.CallAsync("WriteSealed", database, "none", "n1", "plain-title-before"));
        Assert.Contains("plain-title-before", await RawRecordsAsync(page, database), StringComparison.Ordinal);

        Assert.AreEqual("plain-title-before", await page.CallAsync("ReadSealed", database, "key", "n1"));

        var raw = await RawRecordsAsync(page, database);
        Assert.DoesNotContain("plain-title-before", raw, StringComparison.Ordinal);
        Assert.Contains("enc1:", raw, StringComparison.Ordinal);
        Assert.AreEqual("error:store:key", await page.CallAsync("ReadSealed", database, "none", "n1"));
        Assert.AreEqual("plain-title-before", await page.CallAsync("ReadSealed", database, "key", "n1"));
    }

    [TestMethod(DisplayName = "A15: rotating the key re-encrypts every document; only the new key opens the replica afterwards")]
    [DynamicData(nameof(Browsers))]
    public async Task KeyRotation(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var database = Unique("rotate");
        foreach (var id in new[] { "n1", "n2", "n3" })
        {
            Assert.AreEqual("ok", await page.CallAsync("WriteSealed", database, "key", id, "title-" + id));
        }

        var before = await RawRecordsAsync(page, database);
        Assert.AreEqual("3", await page.CallAsync("RotateSealed", database, "key", "key2", -1));

        Assert.AreEqual("title-n2", await page.CallAsync("ReadSealed", database, "key2", "n2"));
        Assert.AreEqual("error:store:key", await page.CallAsync("ReadSealed", database, "key", "n2"));
        var after = await RawRecordsAsync(page, database);
        Assert.DoesNotContain("title-", after, StringComparison.Ordinal);
        Assert.AreNotEqual(before, after);
    }

    [TestMethod(DisplayName = "A15: an interrupted rotation blocks normal opens and finishes when run again")]
    [DynamicData(nameof(Browsers))]
    public async Task InterruptedRotationResumes(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var database = Unique("rotate-resume");
        foreach (var id in new[] { "n1", "n2", "n3" })
        {
            Assert.AreEqual("ok", await page.CallAsync("WriteSealed", database, "key", id, "title-" + id));
        }

        Assert.AreEqual("error:store:interrupted", await page.CallAsync("RotateSealed", database, "key", "key2", 1));
        Assert.AreEqual("error:store:key", await page.CallAsync("ReadSealed", database, "key", "n1"));
        Assert.AreEqual("error:store:key", await page.CallAsync("ReadSealed", database, "key2", "n1"));
        Assert.AreEqual("error:store:key", await page.CallAsync("RotateSealed", database, "key", "key3", -1)); // another target

        Assert.AreEqual("2", await page.CallAsync("RotateSealed", database, "key", "key2", -1));
        foreach (var id in new[] { "n1", "n2", "n3" })
        {
            Assert.AreEqual("title-" + id, await page.CallAsync("ReadSealed", database, "key2", id));
        }
    }

    [TestMethod(DisplayName = "A15: a store opened before a rotation cannot write with the retired key")]
    [DynamicData(nameof(Browsers))]
    public async Task StaleStoreCannotWriteAfterRotation(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        var database = Unique("rotate-stale");
        Assert.AreEqual("ok", await page.CallAsync("WriteSealed", database, "key", "n1", "title-n1"));

        Assert.AreEqual("error:store:key", await page.CallAsync("WriteAfterRotation", database));
        Assert.AreEqual("missing", await page.CallAsync("ReadSealed", database, "key2", "late"));
    }

    [TestMethod(DisplayName = "A14: an open that succeeds after its blocked timeout is closed, so it never blocks a later upgrade")]
    [DynamicData(nameof(Browsers))]
    public async Task AbandonedOpenIsClosed(string browser)
    {
        var database = Unique("blocked");
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        // A schema 3 database held open by a connection that ignores version changes, as an old tab would.
        Assert.AreEqual("ok", await page.Page.EvaluateAsync<string>(
            """
            name => new Promise(resolve => {
              const request = indexedDB.open(name, 3);
              request.onupgradeneeded = () => {
                const db = request.result;
                const records = db.createObjectStore("records", { keyPath: ["collection", "id"] });
                for (const index of ["pending", "dirty", "stale", "visible", "live", "conflicts"]) records.createIndex(index, index + "Key");
                db.createObjectStore("meta", { keyPath: ["collection", "key"] });
              };
              request.onsuccess = () => { window.__holder = request.result; resolve("ok"); };
              request.onerror = () => resolve("error:" + request.error.name);
            })
            """,
            database));

        Assert.AreEqual("error:store:blocked", await page.CallAsync("OpenBlocked", database, 300));
        await page.Page.EvaluateAsync("() => window.__holder.close()");
        await Task.Delay(1000); // the abandoned open now completes

        var upgrade = await page.Page.EvaluateAsync<string>(
            """
            name => new Promise(resolve => {
              const request = indexedDB.open(name, 1000);
              request.onsuccess = () => { request.result.close(); resolve("ok"); };
              request.onerror = () => resolve("error:" + request.error.name);
              request.onblocked = () => resolve("blocked");
            })
            """,
            database);
        Assert.AreEqual("ok", upgrade);
    }

    [TestMethod(DisplayName = "A14: after the browser closes the database (site data cleared), the store reopens it instead of failing forever")]
    public async Task ClosedDatabaseIsReopened()
    {
        var database = Unique("reopen");
        var (context, page) = await NewDeviceAsync("chromium");
        await using var _ = context;
        Assert.AreEqual("ok", await page.CallAsync("OpenReplica", database, "n"));
        Assert.AreEqual("1", await page.CallAsync("Write", "a", "before"));

        var cdp = await context.NewCDPSessionAsync(page.Page);
        await cdp.SendAsync("Storage.clearDataForOrigin", new Dictionary<string, object>
        {
            ["origin"] = _fixture.BaseAddress.GetLeftPart(UriPartial.Authority),
            ["storageTypes"] = "indexeddb",
        });
        await Task.Delay(500);

        Assert.AreEqual("1", await page.CallAsync("Write", "b", "after"));
    }

    [TestMethod(DisplayName = "T44 I01: unavailable IndexedDB is reported, not treated as durable success")]
    [DynamicData(nameof(Browsers))]
    public async Task UnavailableStorageIsReported(string browser)
    {
        var context = await (await _fixture.BrowserAsync(browser)).NewContextAsync();
        await using var _ = context;
        await context.AddInitScriptAsync("Object.defineProperty(window, 'indexedDB', { value: undefined, configurable: true });");
        var page = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);

        Assert.AreEqual("error:store:unavailable", await page.CallAsync("OpenReplica", Unique("no-idb"), "n"));
    }

    [TestMethod(DisplayName = "T43 I17: a schema upgrade from another tab is not blocked; the old tab fails explicitly")]
    [DynamicData(nameof(Browsers))]
    public async Task UpgradeFromAnotherTab(string browser)
    {
        var database = Unique("upgrade");
        var (context, oldTab) = await NewDeviceAsync(browser);
        await using var _ = context;
        var newTab = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await oldTab.CallAsync("OpenReplica", database, "old"));

        // Any version above the current schema (6) stands in for a newer application.
        var upgrade = await newTab.Page.EvaluateAsync<string>(
            """
            name => new Promise(resolve => {
              const request = indexedDB.open(name, 1000);
              request.onsuccess = () => { request.result.close(); resolve("ok"); };
              request.onerror = () => resolve("error:" + request.error.name);
              request.onblocked = () => resolve("blocked");
            })
            """,
            database);

        Assert.AreEqual("ok", upgrade);
        Assert.AreEqual("error:store:outdated", await oldTab.CallAsync("Write", "x", "after upgrade"));
        Assert.AreEqual("error:store:outdated", await oldTab.CallAsync("OpenReplica", database, "old"));
    }

    [TestMethod(DisplayName = "I01 I17: a schema 1 browser database with pending work upgrades to the current schema (6) and still uploads it once")]
    [DynamicData(nameof(Browsers))]
    public async Task SchemaOneUpgradeKeepsPendingWork(string browser)
    {
        _fixture.Authority.Reset();
        var database = Unique("migrate");
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        Assert.AreEqual("ok", await page.CallAsync("OpenReplica", database, "m"));
        Assert.AreEqual("1", await page.CallAsync("Write", "m1", "written by schema 1"));
        var identity = await page.CallAsync("Identity");
        Assert.AreEqual("ok", await page.CallAsync("CloseReplica"));

        // Rebuild the same data as a schema 1 database: the version 1 layout, without the conflict index or fields.
        var rebuilt = await page.Page.EvaluateAsync<string>(
            """
            async name => {
              const done = r => new Promise((ok, fail) => { r.onsuccess = () => ok(r.result); r.onerror = () => fail(r.error); });
              const current = await done(indexedDB.open(name));
              const read = current.transaction(["records", "meta"]);
              const records = await done(read.objectStore("records").getAll());
              const meta = await done(read.objectStore("meta").getAll());
              current.close();
              await done(indexedDB.deleteDatabase(name));
              const open = indexedDB.open(name, 1);
              open.onupgradeneeded = () => {
                const db = open.result;
                const store = db.createObjectStore("records", { keyPath: ["collection", "id"] });
                for (const index of ["pending", "dirty", "stale", "visible", "live"]) store.createIndex(index, index + "Key");
                db.createObjectStore("meta", { keyPath: ["collection", "key"] });
              };
              const v1 = await done(open);
              const write = v1.transaction(["records", "meta"], "readwrite");
              for (const record of records) {
                for (const key of Object.keys(record)) if (key.startsWith("conflict")) delete record[key];
                write.objectStore("records").put(record);
              }
              for (const row of meta) write.objectStore("meta").put(row);
              await new Promise((ok, fail) => { write.oncomplete = ok; write.onerror = () => fail(write.error); });
              const version = v1.version;
              v1.close();
              return `${version}:${records.length}`;
            }
            """,
            database);
        Assert.AreEqual("1:1", rebuilt);

        Assert.AreEqual("ok", await page.CallAsync("OpenReplica", database, "m"));
        Assert.AreEqual(identity, await page.CallAsync("Identity"));
        Assert.IsTrue((await page.QueryAsync()).Single().Dirty);
        Assert.AreEqual(1, (await page.SyncAsync()).Pushed);
        Assert.AreEqual("written by schema 1", _fixture.Authority.Server.Snapshot().Single().Title);
        Assert.AreEqual(1, _fixture.Authority.Server.ReceiptCount);
        Assert.AreEqual(6, await page.Page.EvaluateAsync<int>(
            "name => new Promise(ok => { const r = indexedDB.open(name); r.onsuccess = () => { const v = r.result.version; r.result.close(); ok(v); }; })",
            database));
    }

    [TestMethod(DisplayName = "I17: opening a schema 5 database upgrades it to 6, so a 0.5.0 tab, which would drop conflictEarlier, sentGeneration and confirmedRevision when writing, is closed")]
    [DynamicData(nameof(Browsers))]
    public async Task SchemaFiveUpgradeClosesOlderTabs(string browser)
    {
        var database = Unique("schema5");
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        Assert.AreEqual("ok", await page.CallAsync("OpenReplica", database, "s"));
        Assert.AreEqual("1", await page.CallAsync("Write", "s1", "written before the upgrade"));
        Assert.AreEqual("ok", await page.CallAsync("CloseReplica"));

        // Rebuild the same data as a schema 5 database (the current layout under version 5) and keep it open the way a
        // 0.5.0 tab does: it closes its connection on versionchange.
        var oldTab = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var rebuilt = await oldTab.Page.EvaluateAsync<string>(
            """
            async name => {
              const done = r => new Promise((ok, fail) => { r.onsuccess = () => ok(r.result); r.onerror = () => fail(r.error); });
              const current = await done(indexedDB.open(name));
              const read = current.transaction(["records", "meta"]);
              const store = read.objectStore("records");
              const indexes = [...store.indexNames].map(index => store.index(index)).map(index => ({ name: index.name, keyPath: index.keyPath, multiEntry: index.multiEntry }));
              const records = await done(store.getAll());
              const meta = await done(read.objectStore("meta").getAll());
              current.close();
              await done(indexedDB.deleteDatabase(name));
              const open = indexedDB.open(name, 5);
              open.onupgradeneeded = () => {
                const db = open.result;
                const created = db.createObjectStore("records", { keyPath: ["collection", "id"] });
                for (const index of indexes) created.createIndex(index.name, index.keyPath, { multiEntry: index.multiEntry });
                db.createObjectStore("meta", { keyPath: ["collection", "key"] });
              };
              const v5 = await done(open);
              const write = v5.transaction(["records", "meta"], "readwrite");
              for (const record of records) write.objectStore("records").put(record);
              for (const row of meta) write.objectStore("meta").put(row);
              await new Promise((ok, fail) => { write.oncomplete = ok; write.onerror = () => fail(write.error); });
              window.schema5 = { closed: "open" };
              v5.onversionchange = event => { window.schema5.closed = `${event.oldVersion}->${event.newVersion}`; v5.close(); };
              return `${v5.version}:${records.length}:${indexes.length}`;
            }
            """,
            database);
        Assert.AreEqual("5:1:7", rebuilt);

        Assert.AreEqual("ok", await page.CallAsync("OpenReplica", database, "s"));
        Assert.AreEqual("written before the upgrade", (await page.QueryAsync()).Single().Title);
        Assert.AreEqual("5->6", await oldTab.Page.EvaluateAsync<string>("() => window.schema5.closed"));
        Assert.AreEqual(6, await page.Page.EvaluateAsync<int>(
            "name => new Promise(ok => { const r = indexedDB.open(name); r.onsuccess = () => { const v = r.result.version; r.result.close(); ok(v); }; })",
            database));
    }

    [TestMethod(DisplayName = "G3: DeleteReplicaAsync of one collection keeps the account's other collections; the database goes with the last one")]
    [DynamicData(nameof(Browsers))]
    public async Task DeleteReplicaKeepsOtherCollections(string browser)
    {
        var account = Unique("delete-one");
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        Assert.AreEqual("ok", await page.CallAsync("IndexedDbDeleteReplicaChecks", account));
        Assert.IsFalse(await page.Page.EvaluateAsync<bool>(
            "async name => typeof indexedDB.databases !== 'function' ? false : (await indexedDB.databases()).some(d => d.name === name)",
            $"bsync-{account}"));
    }

    [TestMethod(DisplayName = "G3: a store opened before its replica was deleted cannot write it back; a held database gets a new clock identity")]
    [DynamicData(nameof(Browsers))]
    public async Task DeletedReplicaStaysDeleted(string browser)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        Assert.AreEqual("ok", await page.CallAsync("IndexedDbDeletedReplicaChecks", Unique("delete-held")));
    }

    [TestMethod(DisplayName = "T45 I10: a deleted browser database is detected (new replica id) and repopulated from the server")]
    [DynamicData(nameof(Browsers))]
    public async Task DeletedDatabaseIsRepopulated(string browser)
    {
        _fixture.Authority.Reset();
        var database = Unique("evicted");
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        Assert.AreEqual("ok", await page.CallAsync("OpenReplica", database, "d"));
        await page.CallAsync("Write", "kept", "on the server");
        await page.SyncAsync();
        var before = await page.CallAsync("Identity");

        Assert.AreEqual("ok", await page.CallAsync("CloseReplica"));
        Assert.AreEqual("ok", await page.CallAsync("DeleteDatabase", database));
        Assert.AreEqual("ok", await page.CallAsync("OpenReplica", database, "d"));

        Assert.IsEmpty(await page.QueryAsync());
        Assert.AreNotEqual(before, await page.CallAsync("Identity"));
        await page.SyncAsync();
        Assert.AreEqual("on the server", (await page.QueryAsync()).Single().Title);
    }

    [TestMethod(DisplayName = "T35 I10 I14: after a server restore the browser replica resets, keeps pending edits and hides lost records")]
    [DynamicData(nameof(Browsers))]
    public async Task ResetAfterRestore(string browser)
    {
        _fixture.Authority.Reset();
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;
        Assert.AreEqual("ok", await page.CallAsync("OpenReplica", Unique("reset"), "r"));
        await page.CallAsync("Write", "a", "before backup");
        await page.SyncAsync();
        var backup = _fixture.Authority.Server.CreateBackup();
        await page.CallAsync("Write", "b", "lost by the restore");
        await page.SyncAsync();
        await page.CallAsync("Write", "c", "pending across the restore");

        _fixture.Authority.Restore(backup);
        var result = await page.SyncAsync();

        Assert.IsTrue(result.Reset);
        Assert.AreEqual(1, result.Missing);
        Assert.AreEqual(1, result.Pushed);
        var view = await page.QueryAsync();
        Assert.AreSequenceEqual(["a", "c"], view.Select(d => d.Id));
        AssertEx.All(view, d => Assert.IsFalse(d.Dirty));
    }

    public sealed record CaseResult(string Name, bool Passed, string? Error);

    public sealed record SyncSummary(int Pulled, int Pushed, int Conflicts, bool Complete, bool Reset, int Missing);

    public sealed record DocumentView(string Id, string Title, bool Deleted, bool Dirty);

    /// <summary>A page running the harness, with typed wrappers over its [JSInvokable] methods.</summary>
    public sealed class HarnessPage(IPage page)
    {
        public IPage Page { get; } = page;

        public static async Task<HarnessPage> OpenAsync(IBrowserContext context, Uri baseAddress)
        {
            var page = await context.NewPageAsync();
            var log = new List<string>();
            page.Console += (_, message) => log.Add($"console.{message.Type}: {message.Text}");
            page.PageError += (_, error) => log.Add($"pageerror: {error}");
            page.RequestFailed += (_, request) => log.Add($"requestfailed: {request.Url} {request.Failure}");
            await page.GotoAsync(baseAddress.ToString());
            try
            {
                await page.WaitForFunctionAsync("() => window.bsyncReady === true", null, new PageWaitForFunctionOptions { Timeout = 60_000 });
            }
            catch (TimeoutException error)
            {
                throw new TimeoutException($"The harness did not start. Browser output:\n{string.Join('\n', log.TakeLast(30))}", error);
            }

            return new HarnessPage(page);
        }

        public async Task<string> CallAsync(string method, params object[] args)
        {
            try
            {
                // Two minutes: WebKit moves the chunked check's 17 MiB of encrypted chunks through IndexedDB in about one.
                return await Page.EvaluateAsync<string>(
                    "([method, args]) => DotNet.invokeMethodAsync('Bit.Bsync.Tests.BrowserHost', method, ...args)",
                    new object[] { method, args }).WaitAsync(TimeSpan.FromSeconds(120));
            }
            catch (TimeoutException error)
            {
                var locks = await Page.EvaluateAsync<string>("async () => JSON.stringify(await navigator.locks.query())").WaitAsync(TimeSpan.FromSeconds(5));
                throw new TimeoutException($"Harness call {method} did not finish. Web Locks: {locks}", error);
            }
        }

        public async Task<SyncSummary> SyncAsync()
        {
            var json = await CallAsync("Sync");
            Assert.StartsWith("{", json);
            return JsonSerializer.Deserialize<SyncSummary>(json, Web)!;
        }

        public async Task<List<DocumentView>> QueryAsync()
        {
            var json = await CallAsync("Query");
            Assert.StartsWith("[", json);
            return JsonSerializer.Deserialize<List<DocumentView>>(json, Web)!;
        }
    }
}

# Internals shared between Bsync packages

Port plan item N9. Every `InternalsVisibleTo` between two shipped packages is listed here with what it is used for.
Entries were checked one by one on 2026-12-07: each listed entry is required (the consumer does not compile without it);
the entries that were not required were removed.

## Why these stay internal

The shared members are engine plumbing, not API: deadline accounting, failure classification, rule evaluation, metric
instruments and storage helpers. Making them public would freeze them under the compatibility policy without giving
applications anything they should call. All Bsync packages ship together at one version (bitplatform's single
`ReleaseVersion`), and each package depends on the other Bsync packages it references at exactly its own version
(`Directory.Build.targets`), so updating one alone fails at restore instead of pairing it with internals from another
release at run time. bitplatform uses the same pattern between the packages of one library (for example `Bit.Bmage` and
`Bit.Bmage.Blazor`).

In bitplatform every assembly is strong-named, so each entry needs the `PublicKey` attribute with both keys, as in
`src/Utilities/Bcrdt/Bit.Bcrdt/Bit.Bcrdt.csproj` (plan item K3).

## Package to package

| Provider | Consumer | Errors without it | What the consumer uses |
|---|---|---|---|
| `Bsync` | `Bit.Bsync.Attachments` | 82 | `BsyncCooperativeDeadline` (`Token`, `Remaining`, `Expired`), the `BsyncDiagnostics.Meter` instrument factory |
| `Bsync` | `Bit.Bsync.Offline` | 50 | `BsyncCooperativeDeadline`, `BsyncDiagnostics`, `BsyncOfflineDiagnosticJson` |
| `Bsync` | `Bit.Bsync.Blazor` | 11 | `BsyncQueries`, `BsyncQuery<TDocument>` internals, `BsyncRecordUpdate<TDocument>`, `BsyncUnsubscriber`, `IBsyncProbeReader<TDocument>` (live-query probes that move no write base) |
| `Bsync` | `Bit.Bsync.Server.SqlServer` | 21 | `BsyncOperationFailures`, `BsyncRules<TDocument>` checks (`CheckWrite`, `ResolvePull`, `ResolveHints`, `AcceptsHidden`), `BsyncAuthorityMetrics`, `BsyncReaderChanges` |
| `Bsync` | `Bit.Bsync.Server.PostgreSql` | 22 | the same authority helpers as SQL Server |
| `Bsync` | `Bit.Bsync.Server.AspNetCore` | 3 | `BsyncCanonicalJson.DocumentOptions`: push bodies are parsed for their canonical JSON (protocol §4.2) as the collection's serializer reads them (checked 2026-12-22; the fingerprint helpers it used before are public, `BsyncOperationFingerprint`) |
| `Bsync` | `Bit.Bsync.Server.EntityFrameworkCore` | 23 | the same authority helpers as SQL Server (`BsyncOperationFailures`, `BsyncRules<TDocument>.CheckWrite`/`ResolvePull`/`ResolveHints`, `BsyncPushRequest<TDocument>.AcceptsHidden`, `BsyncCallContext.Bucket`, `BsyncAuthorityMetrics`, `BsyncReaderChanges`) for the EF Core authority |
| `Bit.Bsync.Attachments` | `Bit.Bsync.Attachments.Browser` | 18 | `BsyncStreamingSha256` (the browser blob store hashes what it imports); for encrypting an account's files in place: `BsyncEncryptedBlobCache.TryMigrateAsync`, `RotateReadableAsync`, `ReconcileAbandonedAsync` and `ListRecordedAsync`, `BsyncBlobTransferManager.IsUnfinishedUploadAsync`, `BsyncAttachments.OwnerPrefix`, and the `MetadataPrefixes` of the three (deleting an account's files without their key) |
| `Bit.Bsync.Attachments` | `Bit.Bsync.Maui` | 1 | `IBsyncBlobSizeLimit.MaximumBlobBytes` (the background download inbox records a download larger than the account's cache can hold as `too-large` instead of letting the import refuse it) |
| `Bit.Bsync.Storage.IndexedDb` | `Bit.Bsync.Attachments.Browser` | 20 | `BsyncIndexedDbLocalStore<TDocument>.Call` (the browser blob store maps IndexedDB failures as the replica does) |

Removed because the members became public, so a store of another package gets them too: `Bsync` to
`Bit.Bsync.Storage.Sqlite`, `Bit.Bsync.Storage.Bsqlite` and `Bit.Bsync.Storage.BlazeDb` (`BsyncRecordUpdate<TDocument>.Pure`,
`ResultUnused` and `Adopt` are public read-only hints), and `Bit.Bsync.Attachments` to `Bit.Bsync.Blazor` (`IBsyncPlainBlobCache`
and `IBsyncImportStagingCollector` are public capabilities a cache of your own can declare).

Removed as unused: `Bit.Bsync.Attachments` to `Bit.Bsync.Storage.Sqlite`, `Bit.Bsync.Server.SqlServer` and `Bit.Bsync.Server.PostgreSql`;
`Bit.Bsync.Attachments` to `Bit.Bsync.Offline` (offline packages moved into `Bit.Bsync.Attachments` and `Bit.Bsync.Offline` no longer
references it);
`Bit.Bsync.Attachments` to `Bit.Bsync.Storage.IndexedDb` (the browser's attachment storage moved into `Bit.Bsync.Attachments.Browser`
and `Bit.Bsync.Storage.IndexedDb` no longer references it);
`Bit.Bsync.Offline` to `Bit.Bsync.Blazor` and `Bit.Bsync.Storage.Sqlite`.

`Bit.Bsync.Storage.Sqlite` and `Bit.Bsync.Storage.Bsqlite` share the SQLite schema, statements and record reader as source
(`Bit.Bsync.Storage.Sqlite/Shared/*.cs`, compiled into both as internal types), not through `InternalsVisibleTo`: neither
package depends on the other.

## Package to test project

`Bsync`, `Bit.Bsync.Attachments`, `Bit.Bsync.Offline`, `Bit.Bsync.Blazor`, `Bit.Bsync.Server.AspNetCore` and
`Bit.Bsync.Server.EntityFrameworkCore` expose internals to `Bit.Bsync.Tests`; `Bit.Bsync.Blazor` also to `Bit.Bsync.Tests.BrowserHost`;
`Bit.Bsync.Storage.IndexedDb` and `Bit.Bsync.Attachments.Browser` to both;
`Bit.Bsync.Storage.Sqlite` to `Bit.Bsync.Tests.SqliteEncrypted` and its crash host; `Bit.Bsync.Storage.BlazeDb` to `Bit.Bsync.Tests`
(its table rows, to write a layout a newer Bsync would). In bitplatform these use the repository key only
and the test projects are signed with `src/AssemblyOriginatorKeyFile.snk`.

`Bit.Bsync.Testing` needs no internals: it is built only on the public API, as a third-party authority's tests would be.

# Bsync: type rename map for bitplatform

**Applied on 2026-12-06** (see the port plan's Progress section). The names in the first columns are the pre-rename names; this file is kept as the record of the rename.

Generated from the sources by Roslyn for plan items N1-N4 ([port plan](bitplatform-port-plan.md), decisions Q1 and Q2).
Every type moves to the namespace `Bit.Bsync`. Review the **Proposed** column, then apply the renames with
Roslyn (never text replacement) and keep the frozen identifiers of N6 unchanged.

Rules used for the proposal: a name that starts with `Sync`/`ISync` replaces that word with `Bsync`/`IBsync`;
a name that already starts with `Bsync` keeps it; any other name gets the `Bsync` prefix (`IBsync` for interfaces);
static extension classes that register services or map endpoints are registration classes (`BitBsync...`, Q2).

- Types: 488 (407 public).
- Unchanged: 9.
- Collisions to resolve by hand: 2 rows in 1 groups.
- Files holding more than one top-level type: 71.

## Registration methods (Q2)

Entry points named after the library gain `Bit`; builder methods (`Use...`, `Add<Collection>`, `With...`) keep their names.

| Class today | Method | Proposed class | Proposed method |
|---|---|---|---|
| `BsyncClientServiceCollectionExtensions` | `AddBsync` | `BitBsync` | `AddBitBsyncServices` |
| `ClientServiceCollectionExtensions` | `AddLocalSyncCollection` | `BitBsync` | (unchanged) |
| `BsyncServiceCollectionExtensions` | `AddServerSyncCollection` | `BitBsyncBlazor` | (unchanged) |
| `IndexedDbSyncServiceCollectionExtensions` | `AddBrowserSyncCollection` | `BitBsyncBlazor` | (unchanged) |
| `IndexedDbSyncServiceCollectionExtensions` | `UseIndexedDb` | `BitBsyncBlazor` | (unchanged) |
| `BsyncServerServiceCollectionExtensions` | `AddBsyncServer` | `BitBsyncServer` | `AddBitBsyncServerServices` |
| `BsyncEndpointRouteBuilderExtensions` | `MapBsync` | `BitBsyncServerAspNetCore` | `MapBitBsync` |
| `BsyncWorkflowWorkerExtensions` | `AddBsyncWorkflowWorker` | `BitBsyncServerAspNetCore` | `AddBitBsyncWorkflowWorker` |
| `SyncRetentionServiceCollectionExtensions` | `AddSyncRetention` | `BitBsyncServerAspNetCore` | (unchanged) |
| `PostgreSqlServerBuilderExtensions` | `UsePostgreSql` | `BitBsyncServerPostgreSql` | (unchanged) |
| `SqlServerServerBuilderExtensions` | `UseSqlServer` | `BitBsyncServerSqlServer` | (unchanged) |
| `SqliteClientBuilderExtensions` | `UseSqlite` | `BitBsyncStorageSqlite` | (unchanged) |

## Bsync

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bsync | `Checkpoint` | record struct | public | `BsyncCheckpoint` | Checkpoint.cs |  |
| Bsync | `ISyncEntity` | interface | public | `IBsyncEntity` | ISyncEntity.cs |  |
| Bsync | `LocalWriteReceipt` | record struct | public | `BsyncLocalWriteReceipt` | LocalWriteReceipt.cs |  |
| Bsync | `ResetReasons` | static class | public | `BsyncResetReasons` | ResetReasons.cs |  |
| Bsync | `SyncChange` | record | public | `BsyncChange` | SyncChange.cs |  |
| Bsync | `SyncChangeKind` | enum | public | `BsyncChangeKind` | SyncChangeKind.cs |  |
| Bsync | `SyncDocumentAttribute` | class | public | `BsyncDocumentAttribute` | Documents/SyncDocumentAttributes.cs | shares a file with 4 other type(s) |
| Bsync | `SyncEngine<TDocument>` | class | public | `BsyncEngine` | SyncEngine.cs |  |
| Bsync | `SyncEntity` | class | public | `BsyncEntity` | Documents/SyncDocumentAttributes.cs | shares a file with 4 other type(s) |
| Bsync | `SyncErrorCodes` | static class | public | `BsyncErrorCodes` | SyncErrorCodes.cs |  |
| Bsync | `SyncIds` | static class | public | `BsyncIds` | SyncIds.cs |  |
| Bsync | `SyncIndexedAttribute` | class | public | `BsyncIndexedAttribute` | Documents/SyncDocumentAttributes.cs | shares a file with 4 other type(s) |
| Bsync | `SyncMergeAsCounterAttribute` | class | public | `BsyncMergeAsCounterAttribute` | Documents/SyncDocumentAttributes.cs | shares a file with 4 other type(s) |
| Bsync | `SyncMergeAsSetAttribute` | class | public | `BsyncMergeAsSetAttribute` | Documents/SyncDocumentAttributes.cs | shares a file with 4 other type(s) |
| Bsync | `SyncMode` | enum | public | `BsyncMode` | SyncMode.cs |  |
| Bsync | `SyncOptions<TDocument>` | class | public | `BsyncOptions` | SyncOptions.cs |  |
| Bsync | `SyncProtocolException` | class | public | `BsyncProtocolException` | SyncProtocolException.cs |  |
| Bsync | `SyncReadOnlyException` | class | public | `BsyncReadOnlyException` | SyncReadOnlyException.cs |  |
| Bsync | `SyncResetRequiredException` | class | public | `BsyncResetRequiredException` | SyncResetRequiredException.cs |  |
| Bsync | `SyncResult` | record struct | public | `BsyncResult` | SyncResult.cs |  |
| Bsync | `SyncTransportException` | class | public | `BsyncTransportException` | SyncTransportException.cs |  |
| Bsync.Client | `AccountCredentialsUnavailableException` | class | public | `BsyncAccountCredentialsUnavailableException` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `AccountDeletionJournal` | record | internal | `BsyncAccountDeletionJournal` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `AccountDeletionPolicy` | enum | public | `BsyncAccountDeletionPolicy` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `AccountLifecycleJson` | class | internal | `BsyncAccountLifecycleJson` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `AccountOpenResult` | record | public | `BsyncAccountOpenResult` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `AccountOpenState` | enum | public | `BsyncAccountOpenState` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `AccountPendingWork` | record | public | `BsyncAccountPendingWork` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `AccountResource` | record | public | `BsyncAccountResource` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `AccountResourcePendingWork` | record | public | `BsyncAccountResourcePendingWork` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `AccountResourcesInUseException` | class | public | `BsyncAccountResourcesInUseException` | Client/AccountResourceLock.cs | shares a file with 2 other type(s) |
| Bsync.Client | `AccountScope` | record | public | `BsyncAccountScope` | Client/AccountScope.cs |  |
| Bsync.Client | `BsyncClientBuilder` | class | public | (unchanged) | Client/BsyncClientBuilder.cs | shares a file with 3 other type(s) |
| Bsync.Client | `BsyncClientServiceCollectionExtensions` | static class | public | `BitBsync` | Client/BsyncClientBuilder.cs | registration class (Q2): merge into the project's `BitBsync...` class; shares a file with 3 other type(s) |
| Bsync.Client | `BsyncCollection<TDocument>` | record | public | (unchanged) | Client/BsyncClientBuilder.cs | shares a file with 3 other type(s) |
| Bsync.Client | `ClientServiceCollectionExtensions` | static class | public | `BitBsync` | Client/ClientServiceCollectionExtensions.cs | registration class (Q2): merge into the project's `BitBsync...` class |
| Bsync.Client | `CooperativeDeadline` | class | internal | `BsyncCooperativeDeadline` | Client/CooperativeDeadline.cs |  |
| Bsync.Client | `CredentialRenewal` | enum | public | `BsyncCredentialRenewal` | Client/CredentialRenewal.cs |  |
| Bsync.Client | `CredentialRenewals` | static class | public | `BsyncCredentialRenewals` | Client/CredentialRenewals.cs |  |
| Bsync.Client | `ExecutionLease` | class | public | `BsyncExecutionLease` | Client/ExecutionLease.cs | shares a file with 1 other type(s) |
| Bsync.Client | `FileAccountResourceLock` | class | public | `BsyncFileAccountResourceLock` | Client/AccountResourceLock.cs | shares a file with 2 other type(s) |
| Bsync.Client | `IAccountResourceLock` | interface | public | `IBsyncAccountResourceLock` | Client/AccountResourceLock.cs | shares a file with 2 other type(s) |
| Bsync.Client | `IBsyncClientStorage` | interface | public | (unchanged) | Client/BsyncClientBuilder.cs | shares a file with 3 other type(s) |
| Bsync.Client | `ICoordinatedSession` | interface | internal | `IBsyncCoordinatedSession` | Client/SyncCoordinator.cs | shares a file with 4 other type(s) |
| Bsync.Client | `ILocalKeyProvider` | interface | public | `IBsyncLocalKeyProvider` | Client/LocalKeyAccess.cs | shares a file with 3 other type(s) |
| Bsync.Client | `IntentDefinition<TPayload>` | class | public | `BsyncIntentDefinition` | Client/IntentRequest.cs | shares a file with 4 other type(s) |
| Bsync.Client | `IntentExecutionResult` | record | public | `BsyncIntentExecutionResult` | Client/IntentRequest.cs | shares a file with 4 other type(s) |
| Bsync.Client | `IntentExecutionState` | enum | public | `BsyncIntentExecutionState` | Client/IntentRequest.cs | shares a file with 4 other type(s) |
| Bsync.Client | `IntentRequest` | class | public | `BsyncIntentRequest` | Client/IntentRequest.cs | shares a file with 4 other type(s) |
| Bsync.Client | `IntentStatus` | record | public | `BsyncIntentStatus` | Client/IntentRequest.cs | shares a file with 4 other type(s) |
| Bsync.Client | `ISyncCollection<TDocument>` | interface | public | `IBsyncCollection` | Client/ISyncCollection.cs |  |
| Bsync.Client | `ISyncExecutionLease` | interface | public | `IBsyncExecutionLease` | Client/ExecutionLease.cs | shares a file with 1 other type(s) |
| Bsync.Client | `ISyncPeerChannel` | interface | public | `IBsyncPeerChannel` | Client/SyncPeerChannel.cs | shares a file with 2 other type(s) |
| Bsync.Client | `LiveQuery<TDocument>` | class | public | `BsyncLiveQuery` | Client/LiveQuery.cs |  |
| Bsync.Client | `LocalKeyAccess` | class | public | `BsyncLocalKeyAccess` | Client/LocalKeyAccess.cs | shares a file with 3 other type(s) |
| Bsync.Client | `LocalKeyReference` | record | public | `BsyncLocalKeyReference` | Client/LocalKeyAccess.cs | shares a file with 3 other type(s) |
| Bsync.Client | `LocalKeyState` | enum | public | `BsyncLocalKeyState` | Client/LocalKeyAccess.cs | shares a file with 3 other type(s) |
| Bsync.Client | `LocalReplica<TDocument>` | record | public | `BsyncLocalReplica` | Client/LocalReplica.cs |  |
| Bsync.Client | `LocalSyncCollection<TDocument>` | class | public | `BsyncLocalSyncCollection` | Client/LocalSyncCollection.cs |  |
| Bsync.Client | `Queries` | static class | internal | `BsyncQueries` | Client/Queries.cs |  |
| Bsync.Client | `ReplicaKeyUnavailableException` | class | public | `BsyncReplicaKeyUnavailableException` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `ReplicaMigrationPendingException` | class | public | `BsyncReplicaMigrationPendingException` | Client/AccountLifecycle.cs | shares a file with 11 other type(s) |
| Bsync.Client | `SessionLog` | static class | internal | `BsyncSessionLog` | Client/SessionLog.cs |  |
| Bsync.Client | `SessionTransport<T>` | class | internal | `BsyncSessionTransport` | Client/SessionTransport.cs |  |
| Bsync.Client | `StorageEstimate` | record | public | `BsyncStorageEstimate` | Client/StorageEstimate.cs |  |
| Bsync.Client | `SubscriptionBucket` | class | internal | `BsyncSubscriptionBucket` | Client/SyncSubscriptions.cs | shares a file with 4 other type(s) |
| Bsync.Client | `SubscriptionJson` | class | internal | `BsyncSubscriptionJson` | Client/SyncSubscriptions.cs | shares a file with 4 other type(s) |
| Bsync.Client | `SubscriptionState` | class | internal | `BsyncSubscriptionState` | Client/SyncSubscriptions.cs | shares a file with 4 other type(s) |
| Bsync.Client | `SubscriptionTransport<TDocument>` | class | public | `BsyncSubscriptionTransport` | Client/SyncSubscriptions.cs | shares a file with 4 other type(s) |
| Bsync.Client | `SyncCapabilities` | record | public | `BsyncCapabilities` | Client/SyncCapabilities.cs |  |
| Bsync.Client | `SyncConfirmation` | enum | public | `BsyncConfirmation` | Client/SyncConfirmation.cs |  |
| Bsync.Client | `SyncCoordination` | record | public | `BsyncCoordination` | Client/SyncCoordinator.cs | shares a file with 4 other type(s) |
| Bsync.Client | `SyncCoordinator` | class | public | `BsyncCoordinator` | Client/AccountLifecycle.cs<br>Client/SyncCoordinator.cs | shares a file with 15 other type(s) |
| Bsync.Client | `SyncCoordinatorOptions` | class | public | `BsyncCoordinatorOptions` | Client/SyncCoordinator.cs | shares a file with 4 other type(s) |
| Bsync.Client | `SyncCoordinatorStatus` | record | public | `BsyncCoordinatorStatus` | Client/SyncCoordinator.cs | shares a file with 4 other type(s) |
| Bsync.Client | `SyncDocumentConflict<TDocument>` | record | public | `BsyncDocumentConflict` | Client/SyncDocumentConflict.cs |  |
| Bsync.Client | `SyncDocumentRevision` | record | public | `BsyncDocumentRevision` | Client/SyncGoal.cs | shares a file with 3 other type(s) |
| Bsync.Client | `SyncGoal` | record | public | `BsyncGoal` | Client/SyncGoal.cs | shares a file with 3 other type(s) |
| Bsync.Client | `SyncGoalResult` | record | public | `BsyncGoalResult` | Client/SyncGoal.cs | shares a file with 3 other type(s) |
| Bsync.Client | `SyncIssue` | record | public | `BsyncIssue` | Client/SyncIssue.cs | shares a file with 2 other type(s) |
| Bsync.Client | `SyncIssueKind` | enum | public | `BsyncIssueKind` | Client/SyncIssue.cs | shares a file with 2 other type(s) |
| Bsync.Client | `SyncIssuePage` | record | public | `BsyncIssuePage` | Client/SyncIssue.cs | shares a file with 2 other type(s) |
| Bsync.Client | `SyncItemState` | enum | public | `BsyncItemState` | Client/SyncItemState.cs |  |
| Bsync.Client | `SyncItemStatus` | record | public | `BsyncItemStatus` | Client/SyncItemStatus.cs |  |
| Bsync.Client | `SyncPeerMessage` | record | public | `BsyncPeerMessage` | Client/SyncPeerChannel.cs | shares a file with 2 other type(s) |
| Bsync.Client | `SyncPeerSignal` | enum | public | `BsyncPeerSignal` | Client/SyncPeerChannel.cs | shares a file with 2 other type(s) |
| Bsync.Client | `SyncProgress` | record | public | `BsyncProgress` | Client/SyncGoal.cs | shares a file with 3 other type(s) |
| Bsync.Client | `SyncQuery<TDocument>` | record | public | `BsyncQuery` | Client/SyncQuery.cs |  |
| Bsync.Client | `SyncSession<TDocument>` | class | public | `BsyncSession` | Client/SyncSession.cs |  |
| Bsync.Client | `SyncSessionOptions<TDocument>` | record | public | `BsyncSessionOptions` | Client/SyncSessionOptions.cs |  |
| Bsync.Client | `SyncState` | enum | public | `BsyncState` | Client/SyncState.cs |  |
| Bsync.Client | `SyncStatus` | record | public | `BsyncStatus` | Client/SyncStatus.cs |  |
| Bsync.Client | `SyncSubscriptions` | class | public | `BsyncSubscriptions` | Client/SyncSubscriptions.cs | shares a file with 5 other type(s) |
| Bsync.Client | `SyncSubscriptions<TDocument>` | class | public | `BsyncSubscriptions` | Client/SyncSubscriptions.cs | shares a file with 5 other type(s) |
| Bsync.Client | `SyncWriteResult` | record | public | `BsyncWriteResult` | Client/SyncWriteResult.cs |  |
| Bsync.Client | `Unsubscriber` | class | internal | `BsyncUnsubscriber` | Client/Unsubscriber.cs | resolved: the only copy left |
| Bsync.Clocks | `ClockDriftException` | class | public | `BsyncClockDriftException` | Clocks/ClockDriftException.cs |  |
| Bsync.Clocks | `HlcTimestamp` | record struct | public | `BsyncHlcTimestamp` | Clocks/HlcTimestamp.cs |  |
| Bsync.Clocks | `HybridLogicalClock` | class | public | `BsyncHybridLogicalClock` | Clocks/HybridLogicalClock.cs |  |
| Bsync.Clocks | `IPhysicalClock` | interface | public | `IBsyncPhysicalClock` | Clocks/IPhysicalClock.cs |  |
| Bsync.Clocks | `SystemPhysicalClock` | class | public | `BsyncSystemPhysicalClock` | Clocks/SystemPhysicalClock.cs |  |
| Bsync.Conflicts | `ClientWinsConflictHandler<TDocument>` | class | public | `BsyncClientWinsConflictHandler` | Conflicts/ClientWinsConflictHandler.cs |  |
| Bsync.Conflicts | `ConflictContext<TDocument>` | record | public | `BsyncConflictContext` | Conflicts/ConflictContext.cs |  |
| Bsync.Conflicts | `ConflictOutcome` | enum | public | `BsyncConflictOutcome` | Conflicts/ConflictOutcome.cs |  |
| Bsync.Conflicts | `ConflictResolution<TDocument>` | record | public | `BsyncConflictResolution` | Conflicts/ConflictResolution.cs |  |
| Bsync.Conflicts | `DeferConflictHandler<TDocument>` | class | public | `BsyncDeferConflictHandler` | Conflicts/DeferConflictHandler.cs |  |
| Bsync.Conflicts | `DelegateConflictHandler<TDocument>` | class | public | `BsyncDelegateConflictHandler` | Conflicts/DelegateConflictHandler.cs |  |
| Bsync.Conflicts | `IConflictHandler<TDocument>` | interface | public | `IBsyncConflictHandler` | Conflicts/IConflictHandler.cs |  |
| Bsync.Conflicts | `KeptConflictView` | enum | public | `BsyncKeptConflictView` | Conflicts/KeptConflictView.cs |  |
| Bsync.Conflicts | `LastWriteWinsConflictHandler<TDocument>` | class | public | `BsyncLastWriteWinsConflictHandler` | Conflicts/LastWriteWinsConflictHandler.cs |  |
| Bsync.Conflicts | `ServerWinsConflictHandler<TDocument>` | class | public | `BsyncServerWinsConflictHandler` | Conflicts/ServerWinsConflictHandler.cs |  |
| Bsync.Conflicts | `ThreeWayMerge` | static class | public | `BsyncThreeWayMerge` | Conflicts/ThreeWayMerge.cs |  |
| Bsync.Conflicts | `ThreeWayMergeConflictHandler<TDocument>` | class | public | `BsyncThreeWayMergeConflictHandler` | Conflicts/ThreeWayMergeConflictHandler.cs |  |
| Bsync.Conflicts | `ThreeWayMergeOptions` | record | public | `BsyncThreeWayMergeOptions` | Conflicts/ThreeWayMergeOptions.cs |  |
| Bsync.Conflicts | `ThreeWayMergeResult<TDocument>` | record | public | `BsyncThreeWayMergeResult` | Conflicts/ThreeWayMergeResult.cs |  |
| Bsync.Diagnostics | `OfflineDiagnosticJson` | class | internal | `BsyncOfflineDiagnosticJson` | Diagnostics/OfflineDiagnosticReport.cs | shares a file with 1 other type(s) |
| Bsync.Diagnostics | `OfflineDiagnosticReport` | record | public | `BsyncOfflineDiagnosticReport` | Diagnostics/OfflineDiagnosticReport.cs | shares a file with 1 other type(s) |
| Bsync.Diagnostics | `SyncDiagnostics` | static class | public | `BsyncDiagnostics` | Diagnostics/SyncDiagnostics.cs |  |
| Bsync.Documents | `DocumentCloner` | static class | public | `BsyncDocumentCloner` | Documents/DocumentCloner.cs | shares a file with 2 other type(s) |
| Bsync.Documents | `DocumentUpgrade` | static class | public | `BsyncDocumentUpgrade` | Documents/DocumentUpgrade.cs |  |
| Bsync.Documents | `JsonFingerprint<T>` | class | internal | `BsyncJsonFingerprint` | Documents/DocumentCloner.cs | shares a file with 2 other type(s) |
| Bsync.Documents | `ScratchJson` | static class | internal | `BsyncScratchJson` | Documents/DocumentCloner.cs | shares a file with 2 other type(s) |
| Bsync.Documents | `SyncSchemaMigration` | record | public | `BsyncSchemaMigration` | Documents/SyncSchemaMigrations.cs | shares a file with 1 other type(s) |
| Bsync.Documents | `SyncSchemaMigrations` | class | public | `BsyncSchemaMigrations` | Documents/SyncSchemaMigrations.cs | shares a file with 1 other type(s) |
| Bsync.Protocol | `CheckpointJsonConverter` | class | public | `BsyncCheckpointJsonConverter` | Protocol/CheckpointJsonConverter.cs |  |
| Bsync.Protocol | `HlcTimestampJsonConverter` | class | public | `BsyncHlcTimestampJsonConverter` | Protocol/HlcTimestampJsonConverter.cs |  |
| Bsync.Protocol | `PullRequest` | record struct | public | `BsyncPullRequest` | Protocol/PullRequest.cs |  |
| Bsync.Protocol | `PullResult<TDocument>` | record | public | `BsyncPullResult` | Protocol/PullResult.cs |  |
| Bsync.Protocol | `PushErrorCodes` | static class | public | `BsyncPushErrorCodes` | Protocol/PushErrorCodes.cs |  |
| Bsync.Protocol | `PushOperation<TDocument>` | record | public | `BsyncPushOperation` | Protocol/PushOperation.cs |  |
| Bsync.Protocol | `PushOutcome<TDocument>` | record | public | `BsyncPushOutcome` | Protocol/PushOutcome.cs |  |
| Bsync.Protocol | `PushOutcomeKind` | enum | public | `BsyncPushOutcomeKind` | Protocol/PushOutcomeKind.cs |  |
| Bsync.Protocol | `PushOutcomeKindJsonConverter` | class | public | `BsyncPushOutcomeKindJsonConverter` | Protocol/PushOutcomeKindJsonConverter.cs |  |
| Bsync.Protocol | `PushRequest<TDocument>` | record | public | `BsyncPushRequest` | Protocol/PushRequest.cs |  |
| Bsync.Protocol | `PushResult<TDocument>` | record | public | `BsyncPushResult` | Protocol/PushResult.cs |  |
| Bsync.Protocol | `RemoteChange<TDocument>` | record | public | `BsyncRemoteChange` | Protocol/RemoteChange.cs |  |
| Bsync.Protocol | `StreamEvent<TDocument>` | record | public | `BsyncStreamEvent` | Protocol/StreamEvent.cs |  |
| Bsync.Protocol | `StreamEventKind` | enum | public | `BsyncStreamEventKind` | Protocol/StreamEventKind.cs |  |
| Bsync.Protocol | `SyncFeatures` | static class | public | `BsyncFeatures` | Protocol/SyncFeatures.cs |  |
| Bsync.Protocol | `SyncJsonTypes<TDocument>` | record | public | `BsyncJsonTypes` | Protocol/SyncJsonTypes.cs |  |
| Bsync.Protocol | `SyncLimits` | record | public | `BsyncLimits` | Protocol/SyncLimits.cs |  |
| Bsync.Protocol | `SyncSubscription` | record | public | `BsyncSubscription` | Protocol/SyncSubscription.cs |  |
| Bsync.Protocol | `WireInt64JsonConverter` | class | public | `BsyncWireInt64JsonConverter` | Protocol/WireInt64JsonConverter.cs |  |
| Bsync.Protocol | `WireNullableInt64JsonConverter` | class | public | `BsyncWireNullableInt64JsonConverter` | Protocol/WireNullableInt64JsonConverter.cs |  |
| Bsync.Server | `AuthorityCommit` | record | public | `BsyncAuthorityCommit` | Server/AuthorityCommit.cs |  |
| Bsync.Server | `AuthorityLimits` | record | public | `BsyncAuthorityLimits` | Server/AuthorityLimits.cs |  |
| Bsync.Server | `AuthorityMetrics` | static class | internal | `BsyncAuthorityMetrics` | Server/AuthorityMetrics.cs |  |
| Bsync.Server | `BsyncServerBuilder` | class | public | (unchanged) | Server/BsyncServerBuilder.cs | shares a file with 5 other type(s) |
| Bsync.Server | `BsyncServerCollection<TDocument>` | record | public | (unchanged) | Server/BsyncServerBuilder.cs | shares a file with 5 other type(s) |
| Bsync.Server | `BsyncServerCollections` | class | public | (unchanged) | Server/BsyncServerBuilder.cs | shares a file with 5 other type(s) |
| Bsync.Server | `BsyncServerServiceCollectionExtensions` | static class | public | `BitBsyncServer` | Server/BsyncServerBuilder.cs | registration class (Q2): merge into the project's `BitBsync...` class; shares a file with 5 other type(s) |
| Bsync.Server | `IBsyncServerCollectionVisitor` | interface | public | (unchanged) | Server/BsyncServerBuilder.cs | shares a file with 5 other type(s) |
| Bsync.Server | `IBsyncServerStorage` | interface | public | (unchanged) | Server/BsyncServerBuilder.cs | shares a file with 5 other type(s) |
| Bsync.Server | `InMemorySyncReplicaAudit` | class | public | `BsyncInMemorySyncReplicaAudit` | Server/SyncReplicaAudit.cs | shares a file with 2 other type(s) |
| Bsync.Server | `InMemorySyncServer<TDocument>` | class | public | `BsyncInMemorySyncServer` | Server/InMemorySyncServer.cs |  |
| Bsync.Server | `InMemorySyncServerBackup<TDocument>` | class | public | `BsyncInMemorySyncServerBackup` | Server/InMemorySyncServerBackup.cs |  |
| Bsync.Server | `InMemorySyncServerOptions<TDocument>` | class | public | `BsyncInMemorySyncServerOptions` | Server/InMemorySyncServerOptions.cs |  |
| Bsync.Server | `InProcessTransport<TDocument>` | class | public | `BsyncInProcessTransport` | Server/InProcessTransport.cs |  |
| Bsync.Server | `ISyncAdministration` | interface | public | `IBsyncAdministration` | Server/SyncAdministration.cs | shares a file with 1 other type(s) |
| Bsync.Server | `ISyncAuthority<TDocument>` | interface | public | `IBsyncAuthority` | Server/ISyncAuthority.cs |  |
| Bsync.Server | `ISyncCommitNotifier` | interface | public | `IBsyncCommitNotifier` | Server/ISyncCommitNotifier.cs |  |
| Bsync.Server | `ISyncDocumentReader<TDocument>` | interface | public | `IBsyncDocumentReader` | Server/ISyncDocumentReader.cs |  |
| Bsync.Server | `ISyncPublisher<TDocument>` | interface | public | `IBsyncPublisher` | Server/ISyncPublisher.cs |  |
| Bsync.Server | `ISyncReplicaAudit` | interface | public | `IBsyncReplicaAudit` | Server/SyncReplicaAudit.cs | shares a file with 2 other type(s) |
| Bsync.Server | `ISyncRetentionState` | interface | public | `IBsyncRetentionState` | Server/SyncRetention.cs | shares a file with 3 other type(s) |
| Bsync.Server | `ISyncRetentionTarget` | interface | public | `IBsyncRetentionTarget` | Server/SyncRetention.cs | shares a file with 3 other type(s) |
| Bsync.Server | `ISyncWriteHandler<TDocument>` | interface | public | `IBsyncWriteHandler` | Server/ISyncWriteHandler.cs |  |
| Bsync.Server | `OperationFailures` | static class | internal | `BsyncOperationFailures` | Server/OperationFailures.cs |  |
| Bsync.Server | `ReaderChanges` | static class | internal | `BsyncReaderChanges` | Server/SyncReaderChange.cs | shares a file with 1 other type(s) |
| Bsync.Server | `ReplicaAcknowledgement` | record | public | `BsyncReplicaAcknowledgement` | Server/SyncReplicaAudit.cs | shares a file with 2 other type(s) |
| Bsync.Server | `ScopedAuthority<TDocument>` | class | public | `BsyncScopedAuthority` | Server/ScopedAuthority.cs |  |
| Bsync.Server | `StoredDocument<TDocument>` | record | public | `BsyncStoredDocument` | Server/StoredDocument.cs |  |
| Bsync.Server | `SyncCallContext` | record | public | `BsyncCallContext` | Server/SyncCallContext.cs |  |
| Bsync.Server | `SyncFeedState` | record | public | `BsyncFeedState` | Server/SyncAdministration.cs | shares a file with 1 other type(s) |
| Bsync.Server | `SyncPublishResult` | record | public | `BsyncPublishResult` | Server/SyncPublishResult.cs |  |
| Bsync.Server | `SyncReaderChange<TDocument>` | record | public | `BsyncReaderChange` | Server/SyncReaderChange.cs | shares a file with 1 other type(s) |
| Bsync.Server | `SyncRetention` | class | public | `BsyncRetention` | Server/SyncRetention.cs | shares a file with 3 other type(s) |
| Bsync.Server | `SyncRetentionOptions` | class | public | `BsyncRetentionOptions` | Server/SyncRetention.cs | shares a file with 3 other type(s) |
| Bsync.Server | `SyncRules<TDocument>` | class | public | `BsyncRules` | Server/SyncRules.cs |  |
| Bsync.Server | `SyncWriteContext<TDocument>` | class | public | `BsyncWriteContext` | Server/SyncWriteContext.cs |  |
| Bsync.Server | `SyncWriteDecision<TDocument>` | class | public | `BsyncWriteDecision` | Server/SyncWriteDecision.cs | shares a file with 1 other type(s) |
| Bsync.Server | `SyncWriteDecisionKind` | enum | public | `BsyncWriteDecisionKind` | Server/SyncWriteDecision.cs | shares a file with 1 other type(s) |
| Bsync.Storage | `ILocalStore<TDocument>` | interface | public | `IBsyncLocalStore` | Storage/ILocalStore.cs |  |
| Bsync.Storage | `InMemoryLocalStore<TDocument>` | class | public | `BsyncInMemoryLocalStore` | Storage/InMemoryLocalStore.cs |  |
| Bsync.Storage | `InMemoryOrchestrationStore` | class | public | `BsyncInMemoryOrchestrationStore` | Storage/InMemoryOrchestrationStore.cs |  |
| Bsync.Storage | `IOrchestrationFeatureStore` | interface | public | `IBsyncOrchestrationFeatureStore` | Storage/OrchestrationStore.cs | shares a file with 5 other type(s) |
| Bsync.Storage | `IOrchestrationStore` | interface | public | `IBsyncOrchestrationStore` | Storage/OrchestrationStore.cs | shares a file with 5 other type(s) |
| Bsync.Storage | `LocalStoreIndexing` | static class | public | `BsyncLocalStoreIndexing` | Storage/LocalStoreIndexing.cs |  |
| Bsync.Storage | `LocalStoreUnavailableException` | class | public | `BsyncLocalStoreUnavailableException` | Storage/LocalStoreUnavailableException.cs |  |
| Bsync.Storage | `OrchestrationFence` | record | public | `BsyncOrchestrationFence` | Storage/OrchestrationStore.cs | shares a file with 5 other type(s) |
| Bsync.Storage | `OrchestrationMutation` | record | public | `BsyncOrchestrationMutation` | Storage/OrchestrationStore.cs | shares a file with 5 other type(s) |
| Bsync.Storage | `OrchestrationRecord` | record | public | `BsyncOrchestrationRecord` | Storage/OrchestrationStore.cs | shares a file with 5 other type(s) |
| Bsync.Storage | `OrchestrationValidation` | static class | public | `BsyncOrchestrationValidation` | Storage/OrchestrationStore.cs | shares a file with 5 other type(s) |
| Bsync.Storage | `PendingOperation<TDocument>` | record | public | `BsyncPendingOperation` | Storage/PendingOperation.cs |  |
| Bsync.Storage | `RecordUpdate<TDocument>` | record | public | `BsyncRecordUpdate` | Storage/RecordUpdate.cs |  |
| Bsync.Storage | `RecordUpdateResult<TDocument>` | record | public | `BsyncRecordUpdateResult` | Storage/RecordUpdateResult.cs |  |
| Bsync.Storage | `ReplicaCursor` | record struct | public | `BsyncReplicaCursor` | Storage/ReplicaCursor.cs |  |
| Bsync.Storage | `ReplicaIdentity` | record | public | `BsyncReplicaIdentity` | Storage/ReplicaIdentity.cs |  |
| Bsync.Storage | `SyncConflict<TDocument>` | record | public | `BsyncConflict` | Storage/SyncConflict.cs |  |
| Bsync.Storage | `SyncGroup` | record | public | `BsyncGroup` | Storage/SyncGroup.cs |  |
| Bsync.Storage | `SyncIndex<TDocument>` | class | public | `BsyncIndex` | Storage/SyncIndex.cs | shares a file with 4 other type(s) |
| Bsync.Storage | `SyncIndex<TDocument,TValue>` | class | public | `BsyncIndex` | Storage/SyncIndex.cs | shares a file with 4 other type(s) |
| Bsync.Storage | `SyncIndexCursor` | record struct | public | `BsyncIndexCursor` | Storage/SyncIndex.cs | shares a file with 3 other type(s) |
| Bsync.Storage | `SyncIndexKey` | static class | public | `BsyncIndexKey` | Storage/SyncIndex.cs | shares a file with 3 other type(s) |
| Bsync.Storage | `SyncIndexQuery<TDocument>` | record | public | `BsyncIndexQuery` | Storage/SyncIndex.cs | shares a file with 3 other type(s) |
| Bsync.Storage | `SyncIssueCounts` | record | public | `BsyncIssueCounts` | Storage/SyncIssueCounts.cs |  |
| Bsync.Storage | `SyncRecord<TDocument>` | record | public | `BsyncRecord` | Storage/SyncRecord.cs |  |
| Bsync.Storage | `SyncRejection` | record | public | `BsyncRejection` | Storage/SyncRejection.cs |  |
| Bit.Bsync.Testing | `AuthorityCapabilities` | enum | public | `BsyncAuthorityCapabilities` | Testing/AuthorityCapabilities.cs |  |
| Bit.Bsync.Testing | `AuthorityConformance` | static class | public | `BsyncAuthorityConformance` | Testing/AuthorityConformance.cs |  |
| Bit.Bsync.Testing | `AuthorityConformanceCase` | record | public | `BsyncAuthorityConformanceCase` | Testing/AuthorityConformanceCase.cs |  |
| Bit.Bsync.Testing | `AuthorityConformanceOptions` | class | public | `BsyncAuthorityConformanceOptions` | Testing/AuthorityConformanceOptions.cs |  |
| Bit.Bsync.Testing | `AuthorityUnderTest` | class | public | `BsyncAuthorityUnderTest` | Testing/AuthorityUnderTest.cs |  |
| Bit.Bsync.Testing | `Check` | static class | public | `BsyncCheck` | Testing/Check.cs |  |
| Bit.Bsync.Testing | `ConformanceCase` | record | public | `BsyncConformanceCase` | Testing/ConformanceCase.cs |  |
| Bit.Bsync.Testing | `ConformanceDocument` | class | public | `BsyncConformanceDocument` | Testing/ConformanceDocument.cs |  |
| Bit.Bsync.Testing | `ConformanceFailure` | class | public | `BsyncConformanceFailure` | Testing/ConformanceFailure.cs |  |
| Bit.Bsync.Testing | `ConformanceFault` | class | public | `BsyncConformanceFault` | Testing/ConformanceFault.cs |  |
| Bit.Bsync.Testing | `ConformanceJsonContext` | class | public | `BsyncConformanceJsonContext` | Testing/ConformanceJsonContext.cs |  |
| Bit.Bsync.Testing | `FixedClock` | class | internal | `BsyncFixedClock` | Testing/FixedClock.cs |  |
| Bit.Bsync.Testing | `HttpAuthorityDriver` | class | public | `BsyncHttpAuthorityDriver` | Testing/HttpAuthorityDriver.cs |  |
| Bit.Bsync.Testing | `HttpConformanceServer` | class | public | `BsyncHttpConformanceServer` | Testing/HttpConformanceServer.cs |  |
| Bit.Bsync.Testing | `IAuthorityConformanceDriver` | interface | public | `IBsyncAuthorityConformanceDriver` | Testing/IAuthorityConformanceDriver.cs |  |
| Bit.Bsync.Testing | `InMemoryAuthorityDriver` | class | public | `BsyncInMemoryAuthorityDriver` | Testing/InMemoryAuthorityDriver.cs |  |
| Bit.Bsync.Testing | `LocalStoreConformance` | static class | public | `BsyncLocalStoreConformance` | Testing/LocalStoreConformance.cs |  |
| Bit.Bsync.Testing | `LocalStoreIndexConformance` | static class | public | `BsyncLocalStoreIndexConformance` | Testing/LocalStoreIndexConformance.cs |  |
| Bsync.Transport | `HttpProblems` | static class | internal | `BsyncHttpProblems` | Transport/HttpProblems.cs |  |
| Bsync.Transport | `HttpPullBatch` | class | public | `BsyncHttpPullBatch` | Transport/HttpPullBatch.cs |  |
| Bsync.Transport | `HttpSyncHints` | static class | public | `BsyncHttpSyncHints` | Transport/HttpSyncHints.cs |  |
| Bsync.Transport | `HttpSyncTransport<TDocument>` | class | public | `BsyncHttpSyncTransport` | Transport/HttpSyncTransport.cs |  |
| Bsync.Transport | `HttpSyncTransportOptions` | class | public | `BsyncHttpSyncTransportOptions` | Transport/HttpSyncTransportOptions.cs |  |
| Bsync.Transport | `ISyncTransport<TDocument>` | interface | public | `IBsyncTransport` | Transport/ISyncTransport.cs |  |

## Bit.Bsync.Attachments

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bsync.Blobs | `AttachmentOptions` | class | public | `BsyncAttachmentOptions` | Blobs/Attachments.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `Attachments` | class | public | `BsyncAttachments` | Blobs/Attachments.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `BlobBuiltInMaintenanceResult` | record | public | `BsyncBlobBuiltInMaintenanceResult` | Blobs/BuiltInOwnerMaintenance.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `BlobCacheChunkStore` | class | public | `BsyncBlobCacheChunkStore` | Blobs/BlobChunkStore.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `BlobCacheEntry` | record | public | `BsyncBlobCacheEntry` | Blobs/ManagedBlobCache.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `BlobCacheSummary` | record | internal | `BsyncBlobCacheSummary` | Blobs/ManagedBlobCache.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `BlobCapacityException` | class | public | `BsyncBlobCapacityException` | Blobs/ManagedBlobCache.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `BlobCodes` | static class | public | `BsyncBlobCodes` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `BlobCorruptedException` | class | public | `BsyncBlobCorruptedException` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `BlobDrainResult` | record | public | `BsyncBlobDrainResult` | Blobs/BlobTransferManager.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `BlobEncryption` | class | public | `BsyncBlobEncryption` | Blobs/BlobEncryption.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `BlobOwnerMaintenanceResult` | record | public | `BsyncBlobOwnerMaintenanceResult` | Blobs/BlobOwnerMaintenance.cs | shares a file with 3 other type(s) |
| Bsync.Blobs | `BlobOwnerResolution` | enum | public | `BsyncBlobOwnerResolution` | Blobs/BlobOwnerMaintenance.cs | shares a file with 3 other type(s) |
| Bsync.Blobs | `BlobReconciliationResult` | record | public | `BsyncBlobReconciliationResult` | Blobs/BlobInventoryMaintenance.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `BlobReference` | record | public | `BsyncBlobReference` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `BlobRepairJob` | record | public | `BsyncBlobRepairJob` | Blobs/BlobRepair.cs | shares a file with 3 other type(s) |
| Bsync.Blobs | `BlobRepairState` | enum | public | `BsyncBlobRepairState` | Blobs/BlobRepair.cs | shares a file with 3 other type(s) |
| Bsync.Blobs | `BlobRetiredCollectionResult` | record | public | `BsyncBlobRetiredCollectionResult` | Blobs/BlobRetiredCollectionResult.cs |  |
| Bsync.Blobs | `BlobTransferDirection` | enum | public | `BsyncBlobTransferDirection` | Blobs/BlobTransferManager.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `BlobTransferJob` | record | public | `BsyncBlobTransferJob` | Blobs/BlobTransferManager.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `BlobTransferManager` | class | public | `BsyncBlobTransferManager` | Blobs/BlobRepair.cs<br>Blobs/BlobTransferManager.cs<br>Blobs/BuiltInOwnerMaintenance.cs | shares a file with 13 other type(s) |
| Bsync.Blobs | `BlobTransferManagerOptions` | class | public | `BsyncBlobTransferManagerOptions` | Blobs/BlobTransferManager.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `BlobTransferProgress` | record | public | `BsyncBlobTransferProgress` | Blobs/HttpBlobTransfer.cs | shares a file with 2 other type(s) |
| Bsync.Blobs | `BlobTransferState` | enum | public | `BsyncBlobTransferState` | Blobs/BlobTransferManager.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `BlobUploadStatus` | record | public | `BsyncBlobUploadStatus` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `BlobVerification` | static class | public | `BsyncBlobVerification` | Blobs/BlobVerification.cs | shares a file with 2 other type(s) |
| Bsync.Blobs | `BlobVerificationResult` | enum | public | `BsyncBlobVerificationResult` | Blobs/BlobVerification.cs | shares a file with 2 other type(s) |
| Bsync.Blobs | `BudgetedBlobEncryption` | class | public | `BsyncBudgetedBlobEncryption` | Blobs/EncryptionUsageBudget.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `CacheJson` | class | internal | `BsyncCacheJson` | Blobs/ManagedBlobCache.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `ChunkCleanupResult` | record | public | `BsyncChunkCleanupResult` | Blobs/ChunkedEncryptedBlobCache.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkDescriptor` | record | internal | `BsyncChunkDescriptor` | Blobs/ChunkedEncryptedBlobCache.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkedEncryptedBlobCache` | class | public | `BsyncChunkedEncryptedBlobCache` | Blobs/ChunkedEncryptedBlobCache.cs<br>Blobs/ChunkIntegrityMaintenance.cs<br>Blobs/ChunkStorageObservation.cs | shares a file with 13 other type(s) |
| Bsync.Blobs | `ChunkEnvelope` | record | internal | `BsyncChunkEnvelope` | Blobs/ChunkedEncryptedBlobCache.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkGenerationKey` | record | internal | `BsyncChunkGenerationKey` | Blobs/ChunkIntegrityMaintenance.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkJson` | class | internal | `BsyncChunkJson` | Blobs/ChunkedEncryptedBlobCache.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkKeyRetention` | record | public | `BsyncChunkKeyRetention` | Blobs/ChunkIntegrityMaintenance.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkKeyRetentionPage` | record | public | `BsyncChunkKeyRetentionPage` | Blobs/ChunkIntegrityMaintenance.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkManifest` | record | internal | `BsyncChunkManifest` | Blobs/ChunkedEncryptedBlobCache.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkScrubCheckpoint` | record | internal | `BsyncChunkScrubCheckpoint` | Blobs/ChunkIntegrityMaintenance.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkScrubResult` | record | public | `BsyncChunkScrubResult` | Blobs/ChunkIntegrityMaintenance.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkScrubStatus` | enum | public | `BsyncChunkScrubStatus` | Blobs/ChunkIntegrityMaintenance.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkState` | record | internal | `BsyncChunkState` | Blobs/ChunkedEncryptedBlobCache.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `ChunkStorageObservation` | record | public | `BsyncChunkStorageObservation` | Blobs/ChunkStorageObservation.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `EncryptedBlobCache` | class | public | `BsyncEncryptedBlobCache` | Blobs/EncryptedBlobCache.cs | shares a file with 3 other type(s) |
| Bsync.Blobs | `EncryptedBlobJson` | class | internal | `BsyncEncryptedBlobJson` | Blobs/EncryptedBlobCache.cs | shares a file with 3 other type(s) |
| Bsync.Blobs | `EncryptedBlobPart` | record | internal | `BsyncEncryptedBlobPart` | Blobs/EncryptedBlobCache.cs | shares a file with 3 other type(s) |
| Bsync.Blobs | `EncryptedBlobState` | record | internal | `BsyncEncryptedBlobState` | Blobs/EncryptedBlobCache.cs | shares a file with 3 other type(s) |
| Bsync.Blobs | `EncryptionUsageJson` | class | internal | `BsyncEncryptionUsageJson` | Blobs/EncryptionUsageBudget.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `EncryptionUsageState` | record | internal | `BsyncEncryptionUsageState` | Blobs/EncryptionUsageBudget.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `FileBlobCache` | class | public | `BsyncFileBlobCache` | Blobs/FileBlobCache.cs |  |
| Bsync.Blobs | `FileBlobCacheLock` | class | public | `BsyncFileBlobCacheLock` | Blobs/BlobCacheLock.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `FileBlobSource` | class | public | `BsyncFileBlobSource` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `HttpBlobTransfer` | class | public | `BsyncHttpBlobTransfer` | Blobs/HttpBlobTransfer.cs | shares a file with 2 other type(s) |
| Bsync.Blobs | `HttpBlobTransferOptions` | class | public | `BsyncHttpBlobTransferOptions` | Blobs/HttpBlobTransfer.cs | shares a file with 2 other type(s) |
| Bsync.Blobs | `HttpMultipartUploadProtocol` | class | public | `BsyncHttpMultipartUploadProtocol` | Blobs/HttpMultipartUploadProtocol.cs |  |
| Bsync.Blobs | `IBlobCache` | interface | public | `IBsyncBlobCache` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `IBlobCacheInventory` | interface | public | `IBsyncBlobCacheInventory` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `IBlobCacheLock` | interface | public | `IBsyncBlobCacheLock` | Blobs/BlobCacheLock.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `IBlobCachePagedInventory` | interface | public | `IBsyncBlobCachePagedInventory` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `IBlobCacheReplacement` | interface | public | `IBsyncBlobCacheReplacement` | Blobs/BlobVerification.cs | shares a file with 2 other type(s) |
| Bsync.Blobs | `IBlobChunkStore` | interface | public | `IBsyncBlobChunkStore` | Blobs/BlobChunkStore.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `IBlobOwnerResolver` | interface | public | `IBsyncBlobOwnerResolver` | Blobs/BlobOwnerMaintenance.cs | shares a file with 3 other type(s) |
| Bsync.Blobs | `IBlobSource` | interface | public | `IBsyncBlobSource` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `IEncryptionUsageBudget` | interface | public | `IBsyncEncryptionUsageBudget` | Blobs/EncryptionUsageBudget.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `IImportStagingCollector` | interface | internal | `IBsyncImportStagingCollector` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `IMultipartUploadProtocol` | interface | public | `IBsyncMultipartUploadProtocol` | Blobs/ResumableMultipartUpload.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `IPlainBlobCache` | interface | internal | `IBsyncPlainBlobCache` | Blobs/Blobs.cs | shares a file with 10 other type(s) |
| Bsync.Blobs | `MaintenanceOwnerSupport` | static class | internal | `BsyncMaintenanceOwnerSupport` | Blobs/BuiltInOwnerMaintenance.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `ManagedBlobCache` | class | public | `BsyncManagedBlobCache` | Blobs/BlobInventoryMaintenance.cs<br>Blobs/BlobOwnerMaintenance.cs<br>Blobs/BuiltInOwnerMaintenance.cs<br>Blobs/ManagedBlobCache.cs | shares a file with 12 other type(s) |
| Bsync.Blobs | `MultipartJson` | class | internal | `BsyncMultipartJson` | Blobs/ResumableMultipartUpload.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `MultipartPartReceipt` | record | public | `BsyncMultipartPartReceipt` | Blobs/ResumableMultipartUpload.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `MultipartPartTicket` | record | public | `BsyncMultipartPartTicket` | Blobs/ResumableMultipartUpload.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `MultipartResumeState` | record | internal | `BsyncMultipartResumeState` | Blobs/ResumableMultipartUpload.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `MultipartUploadSession` | record | public | `BsyncMultipartUploadSession` | Blobs/ResumableMultipartUpload.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `OrchestrationEncryptionUsageBudget` | class | public | `BsyncOrchestrationEncryptionUsageBudget` | Blobs/EncryptionUsageBudget.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `PackageOwnerManifests` | static class | internal | `BsyncPackageOwnerManifests` | Blobs/BuiltInOwnerMaintenance.cs | shares a file with 4 other type(s) |
| Bsync.Blobs | `PlatformBlobEncryption` | class | public | `BsyncPlatformBlobEncryption` | Blobs/BlobEncryption.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `RepairJson` | class | internal | `BsyncRepairJson` | Blobs/BlobRepair.cs | shares a file with 3 other type(s) |
| Bsync.Blobs | `ResumableMultipartUpload` | class | public | `BsyncResumableMultipartUpload` | Blobs/ResumableMultipartUpload.cs | shares a file with 6 other type(s) |
| Bsync.Blobs | `StreamingSha256` | class | internal | `BsyncStreamingSha256` | Blobs/StreamingSha256.cs |  |
| Bsync.Blobs | `TransferJson` | class | internal | `BsyncTransferJson` | Blobs/BlobTransferManager.cs | shares a file with 6 other type(s) |
| Bsync.Client | `AccountComposition` | class | public | `BsyncAccountComposition` | Client/AccountComposition.cs | shares a file with 1 other type(s) |
| Bsync.Client | `AccountMaintenance` | class | public | `BsyncAccountMaintenance` | Client/AccountMaintenance.cs | shares a file with 7 other type(s) |
| Bsync.Client | `AccountMaintenanceResult` | record | public | `BsyncAccountMaintenanceResult` | Client/AccountMaintenance.cs | shares a file with 7 other type(s) |
| Bsync.Client | `AccountMaintenanceStep` | record | public | `BsyncAccountMaintenanceStep` | Client/AccountMaintenance.cs | shares a file with 7 other type(s) |
| Bsync.Client | `AccountWorkScope` | class | public | `BsyncAccountWorkScope` | Client/AccountComposition.cs | shares a file with 1 other type(s) |
| Bsync.Client | `MaintenanceCheckpoint` | record | internal | `BsyncMaintenanceCheckpoint` | Client/AccountMaintenance.cs | shares a file with 7 other type(s) |
| Bsync.Client | `MaintenanceJson` | class | internal | `BsyncMaintenanceJson` | Client/AccountMaintenance.cs | shares a file with 7 other type(s) |
| Bsync.Client | `MaintenanceOutcome` | enum | public | `BsyncMaintenanceOutcome` | Client/AccountMaintenance.cs | shares a file with 7 other type(s) |
| Bsync.Client | `MaintenancePageRequest` | record | public | `BsyncMaintenancePageRequest` | Client/AccountMaintenance.cs | shares a file with 7 other type(s) |
| Bsync.Client | `MaintenancePageResult` | record | public | `BsyncMaintenancePageResult` | Client/AccountMaintenance.cs | shares a file with 7 other type(s) |
| Bsync.Storage | `OrchestrationPayloadPolicy` | class | public | `BsyncOrchestrationPayloadPolicy` | Storage/OrchestrationPayloadPolicy.cs |  |
| Bsync.Storage | `ProtectedOrchestrationStore` | class | public | `BsyncProtectedOrchestrationStore` | Storage/ProtectedOrchestrationStore.cs | shares a file with 2 other type(s) |
| Bsync.Storage | `ProtectedPayload` | record | internal | `BsyncProtectedPayload` | Storage/ProtectedOrchestrationStore.cs | shares a file with 2 other type(s) |
| Bsync.Storage | `ProtectedPayloadJson` | class | internal | `BsyncProtectedPayloadJson` | Storage/ProtectedOrchestrationStore.cs | shares a file with 2 other type(s) |

## Bit.Bsync.Blazor

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bit.Bsync.Blazor | `BsyncServiceCollectionExtensions` | static class | public | `BitBsyncBlazor` | BsyncServiceCollectionExtensions.cs | registration class (Q2): merge into the project's `BitBsync...` class |
| Bit.Bsync.Blazor | `ServerSyncClock` | class | public | `BsyncServerSyncClock` | ServerSyncClock.cs |  |
| Bit.Bsync.Blazor | `ServerSyncCollection<TDocument>` | class | public | `BsyncServerSyncCollection` | ServerSyncCollection.cs |  |
| Bit.Bsync.Blazor | `Unsubscriber` | class | internal | (deleted) | Unsubscriber.cs | resolved: identical to the core type; Bit.Bsync.Blazor uses `BsyncUnsubscriber` through InternalsVisibleTo |
| Bit.Bsync.Blazor.Blobs | `BrowserAttachments` | static class | public | `BsyncBrowserAttachments` | Blobs/BrowserAttachments.cs |  |
| Bit.Bsync.Blazor.Blobs | `BrowserBlobCacheLock` | class | public | `BsyncBrowserBlobCacheLock` | Blobs/BrowserBlobCacheLock.cs |  |
| Bit.Bsync.Blazor.Blobs | `BrowserBlobEncryption` | class | public | `BsyncBrowserBlobEncryption` | Blobs/BrowserBlobEncryption.cs |  |
| Bit.Bsync.Blazor.Blobs | `BrowserBlobStore` | class | public | `BsyncBrowserBlobStore` | Blobs/BrowserBlobStore.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Blazor.Blobs | `BrowserStorageEstimate` | record | public | `BsyncBrowserStorageEstimate` | Blobs/BrowserBlobStore.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Blazor.Components | `LiveQueryView<TDocument>` | class | public | `BsyncLiveQueryView` | Components/LiveQueryView.cs |  |
| Bit.Bsync.Blazor.Components | `OfflineDiagnosticReportView` | class | public | `BsyncOfflineDiagnosticReportView` | Components/SyncDiagnosticsPanel.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Blazor.Components | `SyncDiagnosticsPanel<TDocument>` | class | public | `BsyncDiagnosticsPanel` | Components/SyncDiagnosticsPanel.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Blazor.Components | `SyncIssueItem<TDocument>` | record | public | `BsyncIssueItem` | Components/SyncIssueList.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Blazor.Components | `SyncIssueList<TDocument>` | class | public | `BsyncIssueList` | Components/SyncIssueList.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Blazor.Components | `SyncStatusProvider<TDocument>` | class | public | `BsyncStatusProvider` | Components/SyncStatusProvider.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `BrowserAccountResourceLock` | class | public | `BsyncBrowserAccountResourceLock` | IndexedDb/BrowserAccountResourceLock.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `BrowserLifecycleWatcher` | class | public | `BsyncBrowserLifecycleWatcher` | IndexedDb/BrowserLifecycleWatcher.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `BrowserPeerChannel` | class | public | `BsyncBrowserPeerChannel` | IndexedDb/BrowserPeerChannel.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `IdbCommitEntry` | record | internal | `BsyncIdbCommitEntry` | IndexedDb/IdbCommitEntry.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `IdbCommitResult` | record | internal | `BsyncIdbCommitResult` | IndexedDb/IdbRead.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Blazor.IndexedDb | `IdbCursor` | record | internal | `BsyncIdbCursor` | IndexedDb/IdbCursor.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `IdbIndexKeys` | record | internal | `BsyncIdbIndexKeys` | IndexedDb/IdbRecord.cs | shares a file with 2 other type(s) |
| Bit.Bsync.Blazor.IndexedDb | `IdbJsonContext` | class | internal | `BsyncIdbJsonContext` | IndexedDb/IdbJsonContext.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `IdbLiveRecord` | record | internal | `BsyncIdbLiveRecord` | IndexedDb/IdbRecord.cs | shares a file with 2 other type(s) |
| Bit.Bsync.Blazor.IndexedDb | `IdbMeta` | record | internal | `BsyncIdbMeta` | IndexedDb/IdbMeta.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `IdbMetaUpdate` | record | internal | `BsyncIdbMetaUpdate` | IndexedDb/IdbMetaUpdate.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `IdbRead` | record | internal | `BsyncIdbRead` | IndexedDb/IdbRead.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Blazor.IndexedDb | `IdbRecord` | class | internal | `BsyncIdbRecord` | IndexedDb/IdbRecord.cs | shares a file with 2 other type(s) |
| Bit.Bsync.Blazor.IndexedDb | `IndexedDbEncryption` | static class | public | `BsyncIndexedDbEncryption` | IndexedDb/IndexedDbEncryption.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `IndexedDbLocalStore<TDocument>` | class | public | `BsyncIndexedDbLocalStore` | IndexedDb/IndexedDbLocalStore.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `IndexedDbOrchestrationStore` | class | public | `BsyncIndexedDbOrchestrationStore` | IndexedDb/IndexedDbOrchestrationStore.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Blazor.IndexedDb | `IndexedDbReplicaLease` | class | public | `BsyncIndexedDbReplicaLease` | IndexedDb/IndexedDbReplicaLease.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `IndexedDbStoreOptions` | class | public | `BsyncIndexedDbStoreOptions` | IndexedDb/IndexedDbStoreOptions.cs |  |
| Bit.Bsync.Blazor.IndexedDb | `IndexedDbSyncServiceCollectionExtensions` | static class | public | `BitBsyncBlazor` | IndexedDb/IndexedDbSyncServiceCollectionExtensions.cs | registration class (Q2): merge into the project's `BitBsync...` class |
| Bit.Bsync.Blazor.IndexedDb | `OrchestrationJson` | class | internal | `BsyncOrchestrationJson` | IndexedDb/IndexedDbOrchestrationStore.cs | shares a file with 1 other type(s) |

## Bit.Bsync.Generators

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bit.Bsync.Generators | `EquatableArray<T>` | struct | internal | `BsyncEquatableArray` | SyncDocumentGenerator.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Generators | `SyncDocumentGenerator` | class | public | `BsyncDocumentGenerator` | SyncDocumentGenerator.cs | shares a file with 1 other type(s) |
| System.Runtime.CompilerServices | `IsExternalInit` | static class | internal | (unchanged) | Polyfills.cs | compiler polyfill: keeps its name and namespace |

## Bit.Bsync.Maui

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bit.Bsync.Maui | `BackgroundDownloadInbox` | class | public | `BsyncBackgroundDownloadInbox` | BackgroundDownloadInbox.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Maui | `BackgroundDownloadReceipt` | record | public | `BsyncBackgroundDownloadReceipt` | BackgroundDownloadInbox.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Maui | `BackgroundSyncRuntime` | class | public | `BsyncBackgroundSyncRuntime` | BackgroundSyncRuntime.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Maui | `DownloadInboxJson` | class | internal | `BsyncDownloadInboxJson` | BackgroundDownloadInbox.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Maui | `IBackgroundAccountScope` | interface | public | `IBsyncBackgroundAccountScope` | BackgroundSyncRuntime.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Maui | `IBackgroundDownloadScope` | interface | public | `IBsyncBackgroundDownloadScope` | BackgroundDownloadInbox.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Maui | `SecureStorageLocalKeys` | class | public | `BsyncSecureStorageLocalKeys` | SecureStorageLocalKeys.cs |  |

## Bit.Bsync.Offline

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bsync.Blobs | `OfflinePackageItem` | record | public | `BsyncOfflinePackageItem` | Blobs/OfflinePackageManager.cs | shares a file with 9 other type(s) |
| Bsync.Blobs | `OfflinePackageManager` | class | public | `BsyncOfflinePackageManager` | Blobs/OfflinePackageMaintenance.cs<br>Blobs/OfflinePackageManager.cs<br>Blobs/OfflinePackageSets.cs | shares a file with 17 other type(s) |
| Bsync.Blobs | `OfflinePackageManifest` | record | public | `BsyncOfflinePackageManifest` | Blobs/OfflinePackageManager.cs | shares a file with 9 other type(s) |
| Bsync.Blobs | `OfflinePackageReadiness` | enum | public | `BsyncOfflinePackageReadiness` | Blobs/OfflinePackageManager.cs | shares a file with 9 other type(s) |
| Bsync.Blobs | `OfflinePackageSetChild` | record | public | `BsyncOfflinePackageSetChild` | Blobs/OfflinePackageSets.cs | shares a file with 7 other type(s) |
| Bsync.Blobs | `OfflinePackageSetManifest` | record | public | `BsyncOfflinePackageSetManifest` | Blobs/OfflinePackageSets.cs | shares a file with 7 other type(s) |
| Bsync.Blobs | `OfflinePackageSetStatus` | record | public | `BsyncOfflinePackageSetStatus` | Blobs/OfflinePackageSets.cs | shares a file with 7 other type(s) |
| Bsync.Blobs | `OfflinePackageStatus` | record | public | `BsyncOfflinePackageStatus` | Blobs/OfflinePackageManager.cs | shares a file with 9 other type(s) |
| Bsync.Blobs | `PackageJson` | class | internal | `BsyncPackageJson` | Blobs/OfflinePackageManager.cs | shares a file with 9 other type(s) |
| Bsync.Blobs | `PackageOwnerRegistration` | static class | internal | `BsyncPackageOwnerRegistration` | Blobs/OfflinePackageMaintenance.cs | shares a file with 1 other type(s) |
| Bsync.Blobs | `PackagePreparationIssue` | record | public | `BsyncPackagePreparationIssue` | Blobs/OfflinePackageManager.cs | shares a file with 9 other type(s) |
| Bsync.Blobs | `PackagePreparationStatus` | record | public | `BsyncPackagePreparationStatus` | Blobs/OfflinePackageManager.cs | shares a file with 9 other type(s) |
| Bsync.Blobs | `PackageSetJson` | class | internal | `BsyncPackageSetJson` | Blobs/OfflinePackageSets.cs | shares a file with 7 other type(s) |
| Bsync.Blobs | `PackageSetMissingItem` | record | public | `BsyncPackageSetMissingItem` | Blobs/OfflinePackageSets.cs | shares a file with 7 other type(s) |
| Bsync.Blobs | `PackageSetOptionalFailure` | record | public | `BsyncPackageSetOptionalFailure` | Blobs/OfflinePackageSets.cs | shares a file with 7 other type(s) |
| Bsync.Blobs | `PackageSetSnapshot` | class | public | `BsyncPackageSetSnapshot` | Blobs/OfflinePackageSets.cs | shares a file with 7 other type(s) |
| Bsync.Blobs | `PackageSnapshot` | class | public | `BsyncPackageSnapshot` | Blobs/OfflinePackageManager.cs | shares a file with 9 other type(s) |
| Bsync.Blobs | `PackageVerification` | record | internal | `BsyncPackageVerification` | Blobs/OfflinePackageManager.cs | shares a file with 9 other type(s) |
| Bsync.Client | `BackgroundCapabilities` | record | public | `BsyncBackgroundCapabilities` | Client/BackgroundWork.cs | shares a file with 7 other type(s) |
| Bsync.Client | `BackgroundConstraints` | record | public | `BsyncBackgroundConstraints` | Client/BackgroundWork.cs | shares a file with 7 other type(s) |
| Bsync.Client | `BackgroundJson` | class | internal | `BsyncBackgroundJson` | Client/BackgroundWork.cs | shares a file with 7 other type(s) |
| Bsync.Client | `BackgroundWorkDispatcher` | class | public | `BsyncBackgroundWorkDispatcher` | Client/BackgroundWork.cs | shares a file with 7 other type(s) |
| Bsync.Client | `BackgroundWorkOutcome` | enum | public | `BsyncBackgroundWorkOutcome` | Client/BackgroundWork.cs | shares a file with 7 other type(s) |
| Bsync.Client | `BackgroundWorkRequest` | record | public | `BsyncBackgroundWorkRequest` | Client/BackgroundWork.cs | shares a file with 7 other type(s) |
| Bsync.Client | `BackgroundWorkState` | record | public | `BsyncBackgroundWorkState` | Client/BackgroundWork.cs | shares a file with 7 other type(s) |
| Bsync.Client | `IBackgroundWorkScheduler` | interface | public | `IBsyncBackgroundWorkScheduler` | Client/BackgroundWork.cs | shares a file with 7 other type(s) |
| Bsync.Client | `LocalReadModel` | class | public | `BsyncLocalReadModel` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `ReadModelCapacityException` | class | public | `BsyncReadModelCapacityException` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `ReadModelCleanupResult` | record | public | `BsyncReadModelCleanupResult` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `ReadModelGeneration` | record | public | `BsyncReadModelGeneration` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `ReadModelJson` | class | internal | `BsyncReadModelJson` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `ReadModelPage` | record | public | `BsyncReadModelPage` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `ReadModelRetentionOptions` | class | public | `BsyncReadModelRetentionOptions` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `ReadModelRow` | record | public | `BsyncReadModelRow` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `ReadModelSnapshot` | class | public | `BsyncReadModelSnapshot` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `ReadModelStatus` | record | public | `BsyncReadModelStatus` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `ReadModelStorageStatus` | record | public | `BsyncReadModelStorageStatus` | Client/LocalReadModel.cs | shares a file with 10 other type(s) |
| Bsync.Client | `RecoverableWorkflow` | class | public | `BsyncRecoverableWorkflow` | Client/RecoverableWorkflow.cs | shares a file with 4 other type(s) |
| Bsync.Client | `WorkflowJson` | class | internal | `BsyncWorkflowJson` | Client/RecoverableWorkflow.cs | shares a file with 4 other type(s) |
| Bsync.Client | `WorkflowProgress` | record | public | `BsyncWorkflowProgress` | Client/RecoverableWorkflow.cs | shares a file with 4 other type(s) |
| Bsync.Client | `WorkflowStep` | record | public | `BsyncWorkflowStep` | Client/RecoverableWorkflow.cs | shares a file with 4 other type(s) |
| Bsync.Client | `WorkflowStepOutcome` | enum | public | `BsyncWorkflowStepOutcome` | Client/RecoverableWorkflow.cs | shares a file with 4 other type(s) |
| Bsync.Diagnostics | `OfflineDiagnosticExport` | static class | public | `BsyncOfflineDiagnosticExport` | Diagnostics/OfflineDiagnosticExport.cs |  |
| Bsync.Diagnostics | `OfflineMetrics` | class | public | `BsyncOfflineMetrics` | Diagnostics/OfflineMetrics.cs |  |

## Bit.Bsync.Server.AspNetCore

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bit.Bsync.Server.AspNetCore | `AdminEndpoints` | static class | public | `BsyncAdminEndpoints` | AdminEndpoints.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.AspNetCore | `AdminJson` | class | internal | `BsyncAdminJson` | AdminEndpoints.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.AspNetCore | `BsyncEndpointRouteBuilderExtensions` | static class | public | `BitBsyncServerAspNetCore` | BsyncEndpointRouteBuilderExtensions.cs | registration class (Q2): merge into the project's `BitBsync...` class |
| Bit.Bsync.Server.AspNetCore | `BsyncWorkflowWorkerExtensions` | static class | public | `BitBsyncServerAspNetCore` | BsyncWorkflowWorker.cs | registration class (Q2): merge into the project's `BitBsync...` class |
| Bit.Bsync.Server.AspNetCore | `HintHub` | class | internal | `BsyncHintHub` | HintHub.cs |  |
| Bit.Bsync.Server.AspNetCore | `LimitedReadStream` | class | internal | `BsyncLimitedReadStream` | LimitedReadStream.cs |  |
| Bit.Bsync.Server.AspNetCore | `RepeatedFailures` | static class | internal | `BsyncRepeatedFailures` | RepeatedFailures.cs |  |
| Bit.Bsync.Server.AspNetCore | `ServerLog` | static class | internal | `BsyncServerLog` | ServerLog.cs |  |
| Bit.Bsync.Server.AspNetCore | `SyncAdminCollection` | record | public | `BsyncAdminCollection` | AdminEndpoints.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.AspNetCore | `SyncAdminEpochRequest` | record | public | `BsyncAdminEpochRequest` | AdminEndpoints.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.AspNetCore | `SyncCollectionGroupBuilder` | class | public | `BsyncCollectionGroupBuilder` | SyncCollectionGroupBuilder.cs |  |
| Bit.Bsync.Server.AspNetCore | `SyncEndpointOptions` | class | public | `BsyncEndpointOptions` | SyncEndpointOptions.cs |  |
| Bit.Bsync.Server.AspNetCore | `SyncEndpoints` | static class | public | `BsyncEndpoints` | SyncEndpoints.cs |  |
| Bit.Bsync.Server.AspNetCore | `SyncRetentionService` | class | public | `BsyncRetentionService` | SyncRetentionService.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Server.AspNetCore | `SyncRetentionServiceCollectionExtensions` | static class | public | `BitBsyncServerAspNetCore` | SyncRetentionService.cs | registration class (Q2): merge into the project's `BitBsync...` class; shares a file with 1 other type(s) |
| Bit.Bsync.Server.AspNetCore.Blobs | `FileSystemBlobStore` | class | public | `BsyncFileSystemBlobStore` | Blobs/BlobStores.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.AspNetCore.Blobs | `IBlobAccess` | interface | public | `IBsyncBlobAccess` | Blobs/BlobStores.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.AspNetCore.Blobs | `IBlobStore` | interface | public | `IBsyncBlobStore` | Blobs/BlobStores.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.AspNetCore.Blobs | `MultipartServerJson` | class | internal | `BsyncMultipartServerJson` | Blobs/SyncMultipartEndpoints.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Server.AspNetCore.Blobs | `SyncBlobCollector` | static class | public | `BsyncBlobCollector` | Blobs/BlobStores.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.AspNetCore.Blobs | `SyncBlobEndpointOptions` | class | public | `BsyncBlobEndpointOptions` | Blobs/SyncBlobEndpoints.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Server.AspNetCore.Blobs | `SyncBlobEndpoints` | static class | public | `BsyncBlobEndpoints` | Blobs/SyncBlobEndpoints.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Server.AspNetCore.Blobs | `SyncMultipartEndpoints` | static class | public | `BsyncMultipartEndpoints` | Blobs/SyncMultipartEndpoints.cs | shares a file with 1 other type(s) |

## Bit.Bsync.Server.EntityFrameworkCore

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bit.Bsync.Server.EntityFrameworkCore | `EntityFrameworkCollectionExtensions` | static class | public | `BsyncEntityFrameworkCollectionExtensions` | SyncEntitySet.cs | shares a file with 4 other type(s) |
| Bit.Bsync.Server.EntityFrameworkCore | `EntityFrameworkWriteHandler<TDocument,TEntity,TContext>` | class | public | `BsyncEntityFrameworkWriteHandler` | SyncEntitySet.cs | shares a file with 4 other type(s) |
| Bit.Bsync.Server.EntityFrameworkCore | `SyncDbContextExtensions` | static class | public | `BsyncDbContextExtensions` | SyncEntitySet.cs | shares a file with 4 other type(s) |
| Bit.Bsync.Server.EntityFrameworkCore | `SyncEntitySet<TDocument,TEntity>` | class | public | `BsyncEntitySet` | SyncEntitySet.cs | shares a file with 4 other type(s) |
| Bit.Bsync.Server.EntityFrameworkCore | `SyncProjection` | class | public | `BsyncProjection` | SyncEntitySet.cs | shares a file with 4 other type(s) |

## Bit.Bsync.Server.PostgreSql

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bit.Bsync.Server.PostgreSql | `PostgreSqlJson` | class | internal | `BsyncPostgreSqlJson` | PostgreSqlJson.cs |  |
| Bit.Bsync.Server.PostgreSql | `PostgreSqlSchema` | static class | internal | `BsyncPostgreSqlSchema` | PostgreSqlSchema.cs |  |
| Bit.Bsync.Server.PostgreSql | `PostgreSqlSchemaException` | class | public | `BsyncPostgreSqlSchemaException` | PostgreSqlSchemaException.cs |  |
| Bit.Bsync.Server.PostgreSql | `PostgreSqlServerBuilderExtensions` | static class | public | `BitBsyncServerPostgreSql` | PostgreSqlServerBuilderExtensions.cs | registration class (Q2): merge into the project's `BitBsync...` class |
| Bit.Bsync.Server.PostgreSql | `PostgreSqlSyncAuthority<TDocument>` | class | public | `BsyncPostgreSqlSyncAuthority` | PostgreSqlSyncAuthority.cs |  |
| Bit.Bsync.Server.PostgreSql | `PostgreSqlSyncAuthorityOptions<TDocument>` | class | public | `BsyncPostgreSqlSyncAuthorityOptions` | PostgreSqlSyncAuthorityOptions.cs |  |

## Bit.Bsync.Server.SqlServer

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bit.Bsync.Server.SqlServer | `SqlServerJson` | class | internal | `BsyncSqlServerJson` | SqlServerJson.cs |  |
| Bit.Bsync.Server.SqlServer | `SqlServerReplicaAudit` | class | public | `BsyncSqlServerReplicaAudit` | SqlServerReplicaAudit.cs |  |
| Bit.Bsync.Server.SqlServer | `SqlServerSchema` | static class | internal | `BsyncSqlServerSchema` | SqlServerSchema.cs |  |
| Bit.Bsync.Server.SqlServer | `SqlServerSchemaException` | class | public | `BsyncSqlServerSchemaException` | SqlServerSchemaException.cs |  |
| Bit.Bsync.Server.SqlServer | `SqlServerServerBuilderExtensions` | static class | public | `BitBsyncServerSqlServer` | SqlServerServerBuilderExtensions.cs | registration class (Q2): merge into the project's `BitBsync...` class |
| Bit.Bsync.Server.SqlServer | `SqlServerSyncAuthority<TDocument>` | class | public | `BsyncSqlServerSyncAuthority` | SqlServerSyncAuthority.cs |  |
| Bit.Bsync.Server.SqlServer | `SqlServerSyncAuthorityOptions<TDocument>` | class | public | `BsyncSqlServerSyncAuthorityOptions` | SqlServerSyncAuthorityOptions.cs |  |
| Bit.Bsync.Server.SqlServer.Workflows | `ChangeTrackingBatch` | record | public | `BsyncChangeTrackingBatch` | Workflows/SqlServerChangeTrackingCapture.cs | shares a file with 4 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `ChangeTrackingGeneration` | record | public | `BsyncChangeTrackingGeneration` | Workflows/SqlServerCaptureGenerations.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `ChangeTrackingHealth` | record | public | `BsyncChangeTrackingHealth` | Workflows/SqlServerChangeTrackingCapture.cs | shares a file with 4 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `ChangeTrackingSourceKey` | record | public | `BsyncChangeTrackingSourceKey` | Workflows/SqlServerChangeTrackingCapture.cs | shares a file with 4 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `ChangeTrackingSourceTable` | record | public | `BsyncChangeTrackingSourceTable` | Workflows/SqlServerChangeTrackingCapture.cs | shares a file with 4 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `CommandLedgerResult` | record | public | `BsyncCommandLedgerResult` | Workflows/SqlServerCommandLedger.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `ExternalEffect` | record | public | `BsyncExternalEffect` | Workflows/ExternalEffectOutbox.cs | shares a file with 2 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `ExternalEffectDelivery` | static class | public | `BsyncExternalEffectDelivery` | Workflows/ExternalEffectReceiver.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `ExternalEffectOutbox` | class | public | `BsyncExternalEffectOutbox` | Workflows/ExternalEffectOutbox.cs | shares a file with 2 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `ExternalEffectOutcome` | enum | public | `BsyncExternalEffectOutcome` | Workflows/ExternalEffectOutbox.cs | shares a file with 2 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `ExternalEffectStatus` | enum | public | `BsyncExternalEffectStatus` | Workflows/ExternalEffectReceiver.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `ExternalReceiverCapabilities` | record | public | `BsyncExternalReceiverCapabilities` | Workflows/ExternalEffectReceiver.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `IExternalEffectReceiver` | interface | public | `IBsyncExternalEffectReceiver` | Workflows/ExternalEffectReceiver.cs | shares a file with 3 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `SqlServerChangeTrackingCapture` | class | public | `BsyncSqlServerChangeTrackingCapture` | Workflows/SqlServerCaptureGenerations.cs<br>Workflows/SqlServerChangeTrackingCapture.cs | shares a file with 5 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `SqlServerCommandLedger` | static class | public | `BsyncSqlServerCommandLedger` | Workflows/SqlServerCommandLedger.cs | shares a file with 1 other type(s) |
| Bit.Bsync.Server.SqlServer.Workflows | `SqlServerProjectionOutbox` | class | public | `BsyncSqlServerProjectionOutbox` | Workflows/SqlServerProjectionOutbox.cs |  |
| Bit.Bsync.Server.SqlServer.Workflows | `WorkflowSchema` | static class | internal | `BsyncWorkflowSchema` | Workflows/WorkflowSchema.cs |  |

## Bit.Bsync.Storage.Sqlite

| Namespace | Type | Kind | Access | Proposed | File | Notes |
|---|---|---|---|---|---|---|
| Bit.Bsync.Storage.Sqlite | `SqliteAttachments` | static class | public | `BsyncSqliteAttachments` | SqliteAttachments.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteClientBuilderExtensions` | static class | public | `BitBsyncStorageSqlite` | SqliteClientBuilderExtensions.cs | registration class (Q2): merge into the project's `BitBsync...` class |
| Bit.Bsync.Storage.Sqlite | `SqliteDurability` | enum | public | `BsyncSqliteDurability` | SqliteDurability.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteEncryption` | static class | public | `BsyncSqliteEncryption` | SqliteEncryption.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteJson` | class | internal | `BsyncSqliteJson` | SqliteJson.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteLocalStore<TDocument>` | class | public | `BsyncSqliteLocalStore` | SqliteLocalStore.cs<br>SqliteLocalStore.Raw.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteLocalStoreOptions` | class | public | `BsyncSqliteLocalStoreOptions` | SqliteLocalStoreOptions.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteOrchestrationStore` | class | public | `BsyncSqliteOrchestrationStore` | SqliteOrchestrationStore.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteRebuildReport` | record | public | `BsyncSqliteRebuildReport` | SqliteRebuildReport.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteSchema` | static class | internal | `BsyncSqliteSchema` | SqliteSchema.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteStorePool` | static class | public | `BsyncSqliteStorePool` | SqliteStorePool.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteStoreRecovery` | static class | public | `BsyncSqliteStoreRecovery` | SqliteStoreRecovery.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteStoreSchemaException` | class | public | `BsyncSqliteStoreSchemaException` | SqliteStoreSchemaException.cs |  |
| Bit.Bsync.Storage.Sqlite | `SqliteStoreUnreadableException` | class | public | `BsyncSqliteStoreUnreadableException` | SqliteStoreUnreadableException.cs |  |


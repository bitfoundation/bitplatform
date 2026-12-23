using System.Security.Claims;

namespace Bit.Bsync;

/// <summary>
/// The push/pull semantics every <see cref="IBsyncAuthority{TDocument}"/> must provide (docs/protocol.md §4–§6,
/// ADR-002, ADR-005), observed only through the client's <see cref="IBsyncTransport{TDocument}"/>. An authority is not
/// supported until every case its driver can run passes. Provider-specific drills (delayed commits, several
/// processes, crashes, restores from real backups) are tested separately per provider.
/// </summary>
public static class BsyncAuthorityConformance
{
    private const long Now = 1_000_000;

    /// <summary>All cases.</summary>
    public static IReadOnlyList<BsyncAuthorityConformanceCase> Cases { get; } =
    [
        new("Authority: exactly one outcome per operation, in request order", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var outcomes = await Push(client, Op("o1", "a", null), Op("o2", "b", null), Op("o3", "c", null));

            BsyncCheck.Sequence(["o1", "o2", "o3"], outcomes.Select(o => o.OperationId));
            BsyncCheck.True(outcomes.All(o => o.Kind == BsyncPushOutcomeKind.Accepted));
        }),

        new("Authority I05: accepted versions strictly increase per document; a stale base conflicts", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var v1 = (await Push(client, Op("o1", "a", null, "v1")))[0].Version!.Value;
            var v2 = (await Push(client, Op("o2", "a", v1, "v2")))[0].Version!.Value;
            var stale = (await Push(client, Op("o3", "a", v1, "stale")))[0];

            BsyncCheck.True(v2 > v1);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Conflict, stale.Kind);
            BsyncCheck.Equal(v2, stale.Version);
            BsyncCheck.Equal("v2", stale.Document!.Title);
        }),

        new("Authority I05: two writers on the same base cannot both succeed; a same-id insert conflicts", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var v1 = (await Push(client, Op("o0", "a", null)))[0].Version;
            var first = (await Push(client, Op("oa", "a", v1, "A")))[0];
            var second = (await Push(client, Op("ob", "a", v1, "B")))[0];
            var insert = (await Push(client, Op("oc", "a", null, "C")))[0];

            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, first.Kind);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Conflict, second.Kind);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Conflict, insert.Kind);
            BsyncCheck.Equal("A", Single(await PullAll(client)).Document.Title);
        }),

        new("Authority I05: document ids are compared ordinally; ids that differ only by case or a trailing space are distinct documents", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var created = await Push(client, Op("o1", "Readme", null, "mixed"), Op("o2", "README", null, "upper"));
            var spaced = (await Push(client, Op("o3", "Readme ", null, "spaced")))[0];
            var edit = (await Push(client, Op("o4", "README", created[1].Version, "upper v2")))[0];
            var stale = (await Push(client, Op("o5", "Readme", created[1].Version, "stale")))[0];

            BsyncCheck.True(created.Concat([spaced, edit]).All(o => o.Kind == BsyncPushOutcomeKind.Accepted && !o.IsDuplicate));
            BsyncCheck.Equal(BsyncPushOutcomeKind.Conflict, stale.Kind);
            BsyncCheck.Equal("mixed", stale.Document!.Title);
            BsyncCheck.Sequence(
                ["README=upper v2", "Readme =spaced", "Readme=mixed"],
                (await PullAll(client)).Select(c => $"{c.Document.Id}={c.Document.Title}").Order(StringComparer.Ordinal));
        }),

        new("Authority I04: operation ids are compared ordinally; ids that differ only by case or a trailing space are distinct operations", BsyncAuthorityCapabilities.None, async driver =>
        {
            // A case-insensitive or space-padding database collation must not answer one operation with another's receipt.
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var outcomes = await Push(client, Op("op", "a", null, "a"), Op("OP", "b", null, "b"), Op("op ", "c", null, "c"));
            var replay = (await Push(client, Op("OP", "b", null, "b")))[0];

            BsyncCheck.True(outcomes.All(o => o.Kind == BsyncPushOutcomeKind.Accepted && !o.IsDuplicate));
            BsyncCheck.True(replay.IsDuplicate);
            BsyncCheck.Equal(outcomes[1].Version, replay.Version);
            BsyncCheck.Sequence(["a=a", "b=b", "c=c"], (await PullAll(client)).Select(c => $"{c.Document.Id}={c.Document.Title}").Order(StringComparer.Ordinal));
        }),

        new("Authority I04: a duplicate delivery replays the original outcome without a second effect", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var first = (await Push(client, Op("o1", "a", null, "x")))[0];
            var replay = (await Push(client, Op("o1", "a", null, "x")))[0];

            BsyncCheck.True(!first.IsDuplicate);
            BsyncCheck.True(replay.IsDuplicate);
            BsyncCheck.Equal(first.Kind, replay.Kind);
            BsyncCheck.Equal(first.Version, replay.Version);
            BsyncCheck.Equal(first.Version, Single(await PullAll(client)).Version);
        }),

        new("Authority I04: a duplicate of a conflicted operation replays the conflict", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            await Push(client, Op("o0", "a", null));
            var first = (await Push(client, Op("o1", "a", null, "late insert")))[0];
            var replay = (await Push(client, Op("o1", "a", null, "late insert")))[0];

            BsyncCheck.Equal(BsyncPushOutcomeKind.Conflict, first.Kind);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Conflict, replay.Kind);
            BsyncCheck.True(replay.IsDuplicate);
        }),

        new("Authority I04: an operation id reused with a different payload or base is rejected", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var v1 = (await Push(client, Op("o1", "a", null, "x")))[0].Version;
            var differentPayload = (await Push(client, Op("o1", "a", null, "y")))[0];
            var differentBase = (await Push(client, Op("o1", "a", v1, "x")))[0];

            BsyncCheck.Equal(BsyncPushErrorCodes.OperationIdReused, differentPayload.ErrorCode);
            BsyncCheck.Equal(BsyncPushErrorCodes.OperationIdReused, differentBase.ErrorCode);
            BsyncCheck.Equal("x", Single(await PullAll(client)).Document.Title);
        }),

        new("Authority: malformed operations and two operations for one document are rejected individually", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var outcomes = await Push(
                client,
                Op("o1", "a", null),
                Op("o2", "a", null),
                new BsyncPushOperation<BsyncConformanceDocument>("o3", "b", null, Doc("not-b", "t")),
                Op("o4", "c", 0),
                Op("o5", "d", null));

            BsyncCheck.Sequence(
                [BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Rejected, BsyncPushOutcomeKind.Rejected, BsyncPushOutcomeKind.Rejected, BsyncPushOutcomeKind.Accepted],
                outcomes.Select(o => o.Kind));
            BsyncCheck.True(outcomes.Where(o => o.Kind == BsyncPushOutcomeKind.Rejected).All(o => o.ErrorCode == BsyncPushErrorCodes.Invalid));
        }),

        new("Authority: an operation id used twice in one push is rejected the second time; the first keeps its receipt", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var outcomes = await Push(client, Op("o1", "a", null, "first"), Op("o1", "b", null), Op("o2", "c", null));
            var replay = (await Push(client, Op("o1", "a", null, "first")))[0];

            BsyncCheck.Sequence([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Rejected, BsyncPushOutcomeKind.Accepted], outcomes.Select(o => o.Kind));
            BsyncCheck.Equal(BsyncPushErrorCodes.Invalid, outcomes[1].ErrorCode);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, replay.Kind);
            BsyncCheck.True(replay.IsDuplicate);
            BsyncCheck.Equal(outcomes[0].Version, replay.Version);
            BsyncCheck.Sequence(["a", "c"], (await PullAll(client)).Select(c => c.Document.Id).Order(StringComparer.Ordinal));
        }),

        new("Authority I19: a group member reusing an earlier operation id for another change is rejected and the original receipt is kept", BsyncAuthorityCapabilities.Groups, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var first = (await Push(client, Op("x1", "a", null, "x")))[0];
            var reused = await Push(
                client,
                Op("x1", "q", null, "other") with { Group = "g", GroupSize = 2 },
                Op("x2", "r", null, "other") with { Group = "g", GroupSize = 2 });
            var replay = (await Push(client, Op("x1", "a", null, "x")))[0];

            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, first.Kind);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Rejected, reused[0].Kind);
            BsyncCheck.Equal(BsyncPushErrorCodes.OperationIdReused, reused[0].ErrorCode);
            BsyncCheck.True(reused[1].Kind != BsyncPushOutcomeKind.Accepted);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, replay.Kind);
            BsyncCheck.True(replay.IsDuplicate);
            BsyncCheck.Equal(first.Version, replay.Version);
            BsyncCheck.Sequence(["a"], (await PullAll(client)).Select(c => c.Document.Id));
        }),

        new("Authority I19: a group member reusing an operation id of the same push is rejected and nothing of the group is applied", BsyncAuthorityCapabilities.Groups, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var outcomes = await Push(
                client,
                Op("o1", "a", null),
                Op("o1", "b", null) with { Group = "g", GroupSize = 2 },
                Op("o2", "c", null) with { Group = "g", GroupSize = 2 });
            var after = await Push(client, Op("o3", "d", null));

            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, outcomes[0].Kind);
            BsyncCheck.True(outcomes.Skip(1).All(o => o.Kind != BsyncPushOutcomeKind.Accepted));
            BsyncCheck.Equal(BsyncPushOutcomeKind.Rejected, outcomes[1].Kind);
            BsyncCheck.Equal(BsyncPushErrorCodes.Invalid, outcomes[1].ErrorCode);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, after[0].Kind);
            BsyncCheck.Sequence(["a", "d"], (await PullAll(client)).Select(c => c.Document.Id).Order(StringComparer.Ordinal));
        }),

        new("Authority I12: origin timestamps are stored unchanged; far-future ones are rejected with clock-skew", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            var minute = (long)TimeSpan.FromMinutes(1).TotalMilliseconds;

            var stamp = new BsyncHlcTimestamp(Now - 5, 3, "device");
            var ok = (await Push(client, new BsyncPushOperation<BsyncConformanceDocument>("o1", "a", null, new BsyncConformanceDocument { Id = "a", UpdatedAt = stamp })))[0];
            var withinBound = (await Push(client, Op("o2", "b", null, wall: Now + (4 * minute))))[0];
            var future = (await Push(client, Op("o3", "c", null, wall: Now + (60 * minute))))[0];

            BsyncCheck.Equal(stamp, ok.Document!.UpdatedAt);
            BsyncCheck.Equal(stamp, (await PullAll(client)).Single(c => c.Document.Id == "a").Document.UpdatedAt);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, withinBound.Kind);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Rejected, future.Kind);
            BsyncCheck.Equal(BsyncPushErrorCodes.ClockSkew, future.ErrorCode);
            BsyncCheck.True((await PullAll(client)).All(c => c.Document.Id != "c"));
        }),

        new("Authority I18: application validation rejects without writing", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver, validator: (caller, op, _) => op.Document.Title == "bad" && caller.Scope == BsyncCallContext.Anonymous.Scope ? BsyncPushErrorCodes.Forbidden : null);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var outcome = (await Push(client, Op("o1", "a", null, "bad")))[0];

            BsyncCheck.Equal(BsyncPushOutcomeKind.Rejected, outcome.Kind);
            BsyncCheck.Equal(BsyncPushErrorCodes.Forbidden, outcome.ErrorCode);
            BsyncCheck.Equal(0, (await PullAll(client)).Count);
        }),

        new("Authority A3: a validator that throws rejects its operation with server-error; the rest of the batch commits", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver, validator: (_, op, _) => op.Document.Title == "boom" ? throw new InvalidOperationException("validator bug") : null);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var outcomes = await Push(client, Op("o1", "a", null), Op("o2", "b", null, "boom"), Op("o3", "c", null));
            var replay = (await Push(client, Op("o2", "b", null, "boom")))[0];

            BsyncCheck.Sequence([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Rejected, BsyncPushOutcomeKind.Accepted], outcomes.Select(o => o.Kind));
            BsyncCheck.Equal(BsyncPushErrorCodes.ServerError, outcomes[1].ErrorCode);
            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.ServerError), (replay.Kind, replay.ErrorCode));
            BsyncCheck.Sequence(["a", "c"], (await PullAll(client)).Select(c => c.Document.Id).Order(StringComparer.Ordinal));
        }),

        new("Authority A3: an application error code longer than 256 characters rejects its operation with server-error, also on replay; the rest of the batch commits", BsyncAuthorityCapabilities.None, async driver =>
        {
            var code = new string('x', 257);
            await using var authority = await CreateAsync(driver, validator: (_, op, _) => op.Document.Title switch { "long" => code, "longest" => code[..256], _ => null });
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var outcomes = await Push(client, Op("o1", "a", null), Op("o2", "b", null, "long"), Op("o3", "c", null, "longest"));
            var replay = (await Push(client, Op("o2", "b", null, "long")))[0];

            BsyncCheck.Sequence([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Rejected, BsyncPushOutcomeKind.Rejected], outcomes.Select(o => o.Kind));
            BsyncCheck.Equal(BsyncPushErrorCodes.ServerError, outcomes[1].ErrorCode);
            BsyncCheck.Equal(code[..256], outcomes[2].ErrorCode);
            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.ServerError, true), (replay.Kind, replay.ErrorCode, replay.IsDuplicate));
            BsyncCheck.Sequence(["a"], (await PullAll(client)).Select(c => c.Document.Id));
        }),

        new("Authority A4: a write that removes the caller's own read access is accepted without the document when the replica understands removals", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(driver, membership: true);
            var alice = authority.Connect(User("alice"));
            var created = (await Push(alice, Op("o1", "doc", null, "x|alice,bob")))[0];

            var handedAway = (await alice.PushAsync(new BsyncPushRequest<BsyncConformanceDocument>([Op("o2", "doc", created.Version, "x|bob")]) { Features = [BsyncFeatures.Removals] }))
                .Outcomes.Single();
            var oldReplica = (await alice.PushAsync(new BsyncPushRequest<BsyncConformanceDocument>([Op("o3", "other", null, "y|bob")]))).Outcomes.Single();

            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, handedAway.Kind);
            BsyncCheck.Null(handedAway.Document);
            BsyncCheck.True(handedAway.Version > created.Version);
            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (oldReplica.Kind, oldReplica.ErrorCode)); // no feature: as before
            BsyncCheck.Equal("x|bob", (await authority.Connect(User("bob")).PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Changes.Single(c => c.Document.Id == "doc").Document.Title);
        }),

        new("Authority A5: every write to an existing document the caller may not read is answered forbidden alone, whatever its base, content or hooks", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(
                driver,
                validator: (_, op, _) => op.Document.Title.StartsWith("bad", StringComparison.Ordinal) ? "invalid"
                    : op.Document.Title.StartsWith("boom", StringComparison.Ordinal) ? throw new InvalidOperationException("validator bug")
                    : null,
                membership: true);
            var created = (await Push(authority.Connect(User("alice")), Op("o1", "doc", null, "x|alice")))[0];
            var mallory = authority.Connect(User("mallory"));

            var outcomes = new List<BsyncPushOutcome<BsyncConformanceDocument>>();
            foreach (var operation in new[]
            {
                Op("m1", "doc", null, "y|mallory"), // create over an existing id
                Op("m2", "doc", created.Version, "y|mallory"), // the right base
                Op("m3", "doc", created.Version + 7, "y|mallory"), // a wrong base: no conflict, no version
                Op("m4", "doc", created.Version, "bad|mallory"), // the validator would refuse it
                Op("m5", "doc", created.Version, "boom|mallory"), // the validator would throw
                Op("m6", "doc", created.Version, "z|!"), // the readers callback would throw
            })
            {
                outcomes.Add((await Push(mallory, operation))[0]);
            }

            foreach (var outcome in outcomes)
            {
                BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden, (string?)null), (outcome.Kind, outcome.ErrorCode, outcome.Message));
                BsyncCheck.Null(outcome.Document);
            }

            var page = await authority.Connect(User("alice")).PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));
            BsyncCheck.Equal(("x|alice", created.Version), (page.Changes.Single().Document.Title, page.Changes.Single().Version));
        }),

        new("Authority A5: CanChangeReaders sees the readers before and after a write and may refuse the change; a write that keeps them is not asked", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            var asked = new List<(string Caller, string? Current, string Previous, string Proposed)>();
            await using var authority = await CreateAsync(driver, membership: true, canChangeReaders: (caller, change) =>
            {
                var name = caller.Principal.FindFirst(ClaimTypes.Name)?.Value ?? "";
                lock (asked)
                {
                    asked.Add((name, change.Current?.Title, string.Join(",", change.Previous.Order(StringComparer.Ordinal)), string.Join(",", change.Proposed.Order(StringComparer.Ordinal))));
                }

                return change.Current is null || name == "alice"; // alice owns the document; creating is free
            });
            var alice = authority.Connect(User("alice"));
            var bob = authority.Connect(User("bob"));

            var created = (await Push(alice, Op("o1", "doc", null, "x|alice,bob")))[0];
            var edited = (await Push(bob, Op("o2", "doc", created.Version, "y|bob,alice")))[0];
            var widened = (await Push(bob, Op("o3", "doc", edited.Version, "y|alice,bob,mallory")))[0];
            var narrowed = (await Push(bob, Op("o4", "doc", edited.Version, "y|bob")))[0];
            var owner = (await Push(alice, Op("o5", "doc", edited.Version, "z|alice")))[0];

            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, created.Kind);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, edited.Kind); // the same readers: the hook is not asked
            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (widened.Kind, widened.ErrorCode));
            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (narrowed.Kind, narrowed.ErrorCode));
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, owner.Kind);
            BsyncCheck.Sequence(
                [("alice", (string?)null, "", "alice,bob"), ("bob", "y|bob,alice", "alice,bob", "alice,bob,mallory"), ("bob", "y|bob,alice", "alice,bob", "bob"), ("alice", "y|bob,alice", "alice,bob", "alice")],
                asked);
        }),

        new("Authority A3 A5: a readers callback that throws rejects its operation with server-error; the rest of the batch commits", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(driver, membership: true);
            var alice = authority.Connect(User("alice"));

            var outcomes = await Push(alice, Op("o1", "broken", null, "x|!"), Op("o2", "fine", null, "y|alice"));

            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.ServerError), (outcomes[0].Kind, outcomes[0].ErrorCode));
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, outcomes[1].Kind);
        }),

        new("Authority P2: a document above the size limit is rejected with payload-too-large; a pull page ends at the byte budget with hasMore", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver, maxDocumentBytes: 4_000, maxPageBytes: 5_000);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var outcomes = await Push(client, Op("o1", "big", null, new string('x', 5_000)), Op("o2", "a", null, new string('x', 3_000)), Op("o3", "b", null, new string('x', 3_000)));
            var replay = (await Push(client, Op("o1", "big", null, new string('x', 5_000))))[0];
            var first = await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 100));
            var second = await client.PullAsync(new BsyncPullRequest(first.Checkpoint, 100));

            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.PayloadTooLarge), (outcomes[0].Kind, outcomes[0].ErrorCode));
            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.PayloadTooLarge), (replay.Kind, replay.ErrorCode));
            BsyncCheck.Sequence([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Accepted], outcomes.Skip(1).Select(o => o.Kind));
            BsyncCheck.Sequence(["a"], first.Changes.Select(c => c.Document.Id));
            BsyncCheck.True(first.HasMore);
            BsyncCheck.Sequence(["b"], second.Changes.Select(c => c.Document.Id));
            BsyncCheck.True(!second.HasMore);
        }),

        new("Authority I06 I10: the feed pages every committed document once, latest version, tombstones included", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var versions = new Dictionary<string, long?>(StringComparer.Ordinal);
            for (var i = 0; i < 7; i++)
            {
                versions[$"d{i}"] = (await Push(client, Op($"o{i}", $"d{i}", null)))[0].Version!.Value;
            }

            var tombstone = new BsyncConformanceDocument { Id = "d3", Deleted = true, UpdatedAt = new BsyncHlcTimestamp(Now, 1, "n") };
            versions["d3"] = (await Push(client, new BsyncPushOperation<BsyncConformanceDocument>("del", "d3", versions["d3"], tombstone)))[0].Version!.Value;

            var feed = await PullAll(client, batch: 3);

            BsyncCheck.Sequence(
                versions.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}={kv.Value}"),
                feed.OrderBy(c => c.Document.Id, StringComparer.Ordinal).Select(c => $"{c.Document.Id}={c.Version}"));
            BsyncCheck.True(feed.Single(c => c.Document.Id == "d3").Document.Deleted);
        }),

        new("Authority I06 I08: pages respect the requested size and advance the checkpoint until the feed is drained", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            for (var i = 0; i < 10; i++)
            {
                await Push(client, Op($"o{i}", $"d{i:00}", null));
            }

            var pages = 0;
            var seen = new List<string>();
            var checkpoint = BsyncCheckpoint.Start;
            BsyncPullResult<BsyncConformanceDocument> page;
            do
            {
                page = await client.PullAsync(new BsyncPullRequest(checkpoint, 4));
                BsyncCheck.True(page.Changes.Count <= 4);
                BsyncCheck.True(!page.HasMore || page.Checkpoint != checkpoint);
                seen.AddRange(page.Changes.Select(c => c.Document.Id));
                checkpoint = page.Checkpoint;
                pages++;
            }
            while (page.HasMore && pages < 20);

            BsyncCheck.Equal(10, seen.Count);
            BsyncCheck.Equal(10, seen.Distinct(StringComparer.Ordinal).Count());
            BsyncCheck.True(pages >= 3);
            BsyncCheck.Equal(0, (await client.PullAsync(new BsyncPullRequest(checkpoint, 4))).Changes.Count);
        }),

        new("Authority I06: resuming from a checkpoint returns only later changes, and an idle feed is stable", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            await Push(client, Op("o1", "a", null));
            var first = await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));
            var idle = await client.PullAsync(new BsyncPullRequest(first.Checkpoint, 10));

            await Push(client, Op("o2", "b", null));
            var next = await client.PullAsync(new BsyncPullRequest(first.Checkpoint, 10));

            BsyncCheck.Equal(0, idle.Changes.Count);
            BsyncCheck.True(!idle.HasMore);
            BsyncCheck.Sequence(["b"], next.Changes.Select(c => c.Document.Id));
        }),

        new("Authority I14: a write based on a version the authority does not have is accepted when the document does not exist", BsyncAuthorityCapabilities.None, async driver =>
        {
            // A replica's pending edit may be based on state a restore lost; it must not be stranded.
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var outcome = (await Push(client, Op("o1", "restored-away", 41, "pending edit")))[0];

            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, outcome.Kind);
            BsyncCheck.True(outcome.Version > 0);
        }),

        new("Authority I14: a checkpoint issued by another authority requires reset", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var one = await CreateAsync(driver);
            await using var other = await CreateAsync(driver);
            var client = one.Connect(BsyncCallContext.Anonymous);
            await Push(client, Op("o1", "a", null));
            var checkpoint = (await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Checkpoint;

            await BsyncCheck.Throws<BsyncResetRequiredException>(() => other.Connect(BsyncCallContext.Anonymous).PullAsync(new BsyncPullRequest(checkpoint, 10)));
        }),

        new("Authority I07: documents the caller may not read are withheld from pages and outcomes; the checkpoint still advances", BsyncAuthorityCapabilities.None, async driver =>
        {
            await using var authority = await CreateAsync(driver, canRead: (_, document) => !document.Title.StartsWith("secret", StringComparison.Ordinal));
            var client = authority.Connect(BsyncCallContext.Anonymous);

            await Push(client, Op("o1", "open", null, "public"), Op("o2", "hidden", null, "secret"));
            var page = await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));
            var idle = await client.PullAsync(new BsyncPullRequest(page.Checkpoint, 10));
            var conflict = (await Push(client, Op("o3", "hidden", null, "guess")))[0];
            var replay = (await Push(client, Op("o3", "hidden", null, "guess")))[0];

            BsyncCheck.Sequence(["open"], page.Changes.Select(c => c.Document.Id));
            BsyncCheck.Equal(0, idle.Changes.Count);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Rejected, conflict.Kind);
            BsyncCheck.Equal(BsyncPushErrorCodes.Forbidden, conflict.ErrorCode);
            BsyncCheck.Null(conflict.Document);
            BsyncCheck.Equal(BsyncPushErrorCodes.Forbidden, replay.ErrorCode);
            BsyncCheck.Null(replay.Document);
        }),

        new("Authority I07 I14: a changed scope fingerprint refuses the old checkpoint with reason scope-changed", BsyncAuthorityCapabilities.None, async driver =>
        {
            var grants = "a";
            await using var authority = await CreateAsync(driver, scopeFingerprint: _ => grants);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            await Push(client, Op("o1", "a", null));
            var checkpoint = (await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Checkpoint;
            var unchanged = await client.PullAsync(new BsyncPullRequest(checkpoint, 10));

            grants = "a,b";
            var reset = await Catch<BsyncResetRequiredException>(() => client.PullAsync(new BsyncPullRequest(checkpoint, 10)));
            var fresh = await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));

            BsyncCheck.Equal(0, unchanged.Changes.Count);
            BsyncCheck.Equal(BsyncResetReasons.ScopeChanged, reset.Reason);
            BsyncCheck.Sequence(["a"], fresh.Changes.Select(c => c.Document.Id));
        }),

        new("Authority I07: scopes have isolated feeds, versions and receipts; a checkpoint never crosses scopes", BsyncAuthorityCapabilities.ScopeIsolation, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var a = authority.Connect(Caller("tenant-a"));
            var b = authority.Connect(Caller("tenant-b"));

            var inA = (await Push(a, Op("o1", "shared-id", null, "a's")))[0];
            var inB = (await Push(b, Op("o1", "shared-id", null, "b's")))[0];
            await Push(b, Op("o2", "only-b", null));
            var pageA = await a.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));
            var pageB = await b.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));

            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, inA.Kind);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, inB.Kind);
            BsyncCheck.True(!inB.IsDuplicate);
            BsyncCheck.Sequence(["shared-id=a's"], pageA.Changes.Select(c => $"{c.Document.Id}={c.Document.Title}"));
            BsyncCheck.Sequence(["only-b", "shared-id"], pageB.Changes.Select(c => c.Document.Id).Order(StringComparer.Ordinal));
            BsyncCheck.Equal("b's", pageB.Changes.Single(c => c.Document.Id == "shared-id").Document.Title);
            await BsyncCheck.Throws<BsyncResetRequiredException>(() => b.PullAsync(new BsyncPullRequest(pageA.Checkpoint, 10)));
        }),

        new("Authority I07: scopes are compared ordinally; scopes that differ only by case or a trailing space are isolated", BsyncAuthorityCapabilities.ScopeIsolation, async driver =>
        {
            // A case-insensitive or space-padding database collation must not put two tenants in one feed (§2.2).
            await using var authority = await CreateAsync(driver);
            var scopes = new[] { "acme", "ACME", "acme " };
            var outcomes = new List<BsyncPushOutcome<BsyncConformanceDocument>>();
            foreach (var scope in scopes)
            {
                outcomes.Add((await Push(authority.Connect(Caller(scope)), Op("o1", "doc", null, $"{scope}'s")))[0]);
            }

            var pages = new List<BsyncPullResult<BsyncConformanceDocument>>();
            foreach (var scope in scopes)
            {
                pages.Add(await authority.Connect(Caller(scope)).PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10)));
            }

            // Each scope's first write is its own (no replay of another scope's receipt, no conflict with its document).
            BsyncCheck.True(outcomes.All(o => o.Kind == BsyncPushOutcomeKind.Accepted && !o.IsDuplicate));
            BsyncCheck.Equal("acme's", Single(pages[0].Changes).Document.Title);
            BsyncCheck.Equal("ACME's", Single(pages[1].Changes).Document.Title);
            BsyncCheck.Equal("acme 's", Single(pages[2].Changes).Document.Title);
            await BsyncCheck.Throws<BsyncResetRequiredException>(() => authority.Connect(Caller("ACME")).PullAsync(new BsyncPullRequest(pages[0].Checkpoint, 10)));
        }),

        new("Authority I04 I05 I19: a dependency group is applied all-or-nothing; aborted members get no receipt; incomplete groups are refused", BsyncAuthorityCapabilities.Groups, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var features = (await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 1))).Features;
            var taken = (await Push(client, Op("seed", "taken", null, "exists")))[0].Version;
            var aborted = await Push(
                client,
                Op("g1", "fresh", null, "x") with { Group = "grp", GroupSize = 2 },
                Op("g2", "taken", null, "y") with { Group = "grp", GroupSize = 2 });
            var afterAbort = await PullAll(client);
            var incomplete = await Push(client, Op("g3", "fresh", null, "x") with { Group = "grp2", GroupSize = 2 });
            var retried = await Push(
                client,
                Op("g1", "fresh", null, "x") with { Group = "grp", GroupSize = 2 },
                Op("g4", "taken", taken, "y") with { Group = "grp", GroupSize = 2 });
            var feed = await PullAll(client);

            BsyncCheck.True(features?.Contains(BsyncFeatures.Groups) == true);
            BsyncCheck.Equal(BsyncPushOutcomeKind.RetryLater, aborted[0].Kind);
            BsyncCheck.Equal(BsyncPushErrorCodes.GroupAborted, aborted[0].ErrorCode);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Conflict, aborted[1].Kind);
            BsyncCheck.Sequence(["taken"], afterAbort.Select(c => c.Document.Id));
            BsyncCheck.Equal(BsyncPushOutcomeKind.Rejected, incomplete[0].Kind);
            BsyncCheck.Equal(BsyncPushErrorCodes.Invalid, incomplete[0].ErrorCode);
            BsyncCheck.True(retried.All(o => o.Kind == BsyncPushOutcomeKind.Accepted && !o.IsDuplicate));
            BsyncCheck.Sequence(["fresh=x", "taken=y"], feed.Select(c => $"{c.Document.Id}={c.Document.Title}").Order(StringComparer.Ordinal));
        }),

        new("Authority T32 T33 I10: purged tombstones expire older checkpoints and refuse resurrection with base-expired", BsyncAuthorityCapabilities.Retention, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var gone = (await Push(client, Op("o1", "gone", null)))[0].Version!.Value;
            await Push(client, Op("o2", "kept", null));
            var early = (await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 1))).Checkpoint;
            var tombstone = new BsyncConformanceDocument { Id = "gone", Deleted = true, UpdatedAt = new BsyncHlcTimestamp(Now, 1, "n") };
            var deleted = (await Push(client, new BsyncPushOperation<BsyncConformanceDocument>("o3", "gone", gone, tombstone)))[0].Version!.Value;
            var current = (await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 100))).Checkpoint;

            await authority.PurgeTombstonesAsync(BsyncCallContext.Anonymous.Scope, deleted);
            var expired = await Catch<BsyncResetRequiredException>(() => client.PullAsync(new BsyncPullRequest(early, 10)));
            var stillValid = await client.PullAsync(new BsyncPullRequest(current, 10));
            var resurrect = (await Push(client, Op("o4", "gone", gone, "edited offline")))[0];
            var recreate = (await Push(client, Op("o5", "gone", null, "written again")))[0];
            var snapshot = await PullAll(client);

            BsyncCheck.Equal(BsyncResetReasons.Expired, expired.Reason);
            BsyncCheck.Equal(0, stillValid.Changes.Count);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Rejected, resurrect.Kind);
            BsyncCheck.Equal(BsyncPushErrorCodes.BaseExpired, resurrect.ErrorCode);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, recreate.Kind);
            BsyncCheck.Sequence(["gone=written again", "kept=t"], snapshot.Select(c => $"{c.Document.Id}={c.Document.Title}").Order(StringComparer.Ordinal));
        }),

        new("Authority T32 I10: a checkpoint issued for an empty feed expires once a purge passes it; a pull from the start does not", BsyncAuthorityCapabilities.Retention, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            // The replica pulled an empty feed (an issued checkpoint at version 0), then wrote a document another replica
            // deleted. Once that tombstone is purged, resuming at version 0 can no longer tell the replica about the delete.
            var empty = await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));
            var created = (await Push(client, Op("o1", "gone", null)))[0].Version!.Value;
            var beforePurge = await client.PullAsync(new BsyncPullRequest(empty.Checkpoint, 10));
            var deleted = (await Push(client, new BsyncPushOperation<BsyncConformanceDocument>("o2", "gone", created, Tombstone("gone"))))[0].Version!.Value;
            await authority.PurgeTombstonesAsync(BsyncCallContext.Anonymous.Scope, deleted);
            var expired = await Catch<BsyncResetRequiredException>(() => client.PullAsync(new BsyncPullRequest(empty.Checkpoint, 10)));
            var fromStart = await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));

            BsyncCheck.Equal(0, empty.Changes.Count);
            BsyncCheck.True(!empty.Checkpoint.IsStart);
            BsyncCheck.Sequence(["gone"], beforePurge.Changes.Select(c => c.Document.Id));
            BsyncCheck.Equal(BsyncResetReasons.Expired, expired.Reason);
            BsyncCheck.Equal(0, fromStart.Changes.Count);
        }),

        new("Authority T32: a snapshot read in pages crosses the retention horizon; a purge of a delete it may need expires it", BsyncAuthorityCapabilities.Retention, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            var a = (await Push(client, Op("o1", "a", null)))[0].Version!.Value;
            await Push(client, Op("o2", "b", null));
            await Push(client, Op("o3", "c", null));
            var gone = (await Push(client, Op("o4", "gone", null)))[0].Version!.Value;
            var deleted = (await Push(client, new BsyncPushOperation<BsyncConformanceDocument>("o5", "gone", gone, Tombstone("gone"))))[0].Version!.Value;
            await authority.PurgeTombstonesAsync(BsyncCallContext.Anonymous.Scope, deleted);

            // Every live document is older than the horizon: pages of one still reach the end, and the end resumes.
            var snapshot = new List<string>();
            var checkpoint = BsyncCheckpoint.Start;
            for (var pages = 0; pages < 10; pages++)
            {
                var page = await client.PullAsync(new BsyncPullRequest(checkpoint, 1));
                BsyncCheck.True(!page.HasMore || page.Checkpoint != checkpoint);
                snapshot.AddRange(page.Changes.Select(c => c.Document.Id));
                checkpoint = page.Checkpoint;
                if (!page.HasMore)
                {
                    break;
                }
            }

            await Push(client, Op("o6", "d", null));
            var after = await client.PullAsync(new BsyncPullRequest(checkpoint, 10));

            // A snapshot that already read "a" cannot learn of its delete once that tombstone is purged.
            var started = (await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 1))).Checkpoint;
            var removed = (await Push(client, new BsyncPushOperation<BsyncConformanceDocument>("o7", "a", a, Tombstone("a"))))[0].Version!.Value;
            await authority.PurgeTombstonesAsync(BsyncCallContext.Anonymous.Scope, removed);
            var expired = await Catch<BsyncResetRequiredException>(() => client.PullAsync(new BsyncPullRequest(started, 1)));

            BsyncCheck.Sequence(["a", "b", "c"], snapshot);
            BsyncCheck.Sequence(["d"], after.Changes.Select(c => c.Document.Id));
            BsyncCheck.Equal(BsyncResetReasons.Expired, expired.Reason);
        }),

        new("Authority T11 I04: after its receipt is purged, a replayed operation is answered as a conflict and never applied twice", BsyncAuthorityCapabilities.Retention, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var v1 = (await Push(client, Op("o1", "a", null, "one")))[0].Version!.Value;
            var v2 = (await Push(client, Op("o2", "a", v1, "two")))[0].Version!.Value;
            await authority.PurgeReceiptsAsync(BsyncCallContext.Anonymous.Scope, v2);
            var replay = (await Push(client, Op("o2", "a", v1, "two")))[0];

            BsyncCheck.Equal(BsyncPushOutcomeKind.Conflict, replay.Kind);
            BsyncCheck.Equal(v2, replay.Version);
            BsyncCheck.Equal(v2, Single(await PullAll(client)).Version);
        }),

        new("Authority T35 I14: a new epoch refuses older checkpoints with reason epoch, keeps the documents and never reuses a version", BsyncAuthorityCapabilities.NewEpoch, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var v1 = (await Push(client, Op("o1", "a", null)))[0].Version!.Value;
            var checkpoint = (await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Checkpoint;
            var floor = v1 + 1000;

            await authority.BeginNewEpochAsync(floor);
            var reset = await Catch<BsyncResetRequiredException>(() => client.PullAsync(new BsyncPullRequest(checkpoint, 10)));
            var next = (await Push(client, Op("o2", "b", null)))[0];
            var snapshot = await PullAll(client);

            BsyncCheck.Equal(BsyncResetReasons.Epoch, reset.Reason);
            BsyncCheck.True(next.Version > floor);
            BsyncCheck.Sequence(["a", "b"], snapshot.Select(c => c.Document.Id).Order(StringComparer.Ordinal));
        }),

        new("Authority A2 I14: a feed first written after a new epoch starts above the version floor", BsyncAuthorityCapabilities.NewEpoch | BsyncAuthorityCapabilities.ScopeIsolation, async driver =>
        {
            // The restored backup predates this scope's feed, so the lost history may have issued any version up to the
            // floor in it; a base version from that history must never match a new document state.
            await using var authority = await CreateAsync(driver);
            var existing = authority.Connect(Caller("tenant-a"));
            var v1 = (await Push(existing, Op("o1", "a", null)))[0].Version!.Value;
            var floor = v1 + 1000;

            await authority.BeginNewEpochAsync(floor);
            var created = authority.Connect(Caller("tenant-new"));
            var first = (await Push(created, Op("o1", "x", null)))[0];
            var stale = (await Push(created, Op("o2", "x", 1, "from lost history")))[0];

            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, first.Kind);
            BsyncCheck.True(first.Version > floor);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Conflict, stale.Kind);
        }),

        new("Authority B3: a published document gets a version and a timestamp; republishing unchanged content adds no feed entry", BsyncAuthorityCapabilities.Publisher, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            var publisher = authority.Publisher!;
            var scope = BsyncCallContext.Anonymous.Scope;

            var first = await publisher.UpsertAsync(scope, new BsyncConformanceDocument { Id = "p", Title = "projected" });
            var page = await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));
            var again = await publisher.UpsertAsync(scope, new BsyncConformanceDocument { Id = "p", Title = "projected" });
            var idle = await client.PullAsync(new BsyncPullRequest(page.Checkpoint, 10));
            var changed = await publisher.UpsertAsync(scope, new BsyncConformanceDocument { Id = "p", Title = "changed" });
            var next = await client.PullAsync(new BsyncPullRequest(page.Checkpoint, 10));

            BsyncCheck.Equal(new BsyncPublishResult(1, 0, 0), first);
            BsyncCheck.True(Single(page.Changes).Document.UpdatedAt != default);
            BsyncCheck.Equal(new BsyncPublishResult(0, 1, 0), again);
            BsyncCheck.Equal(0, idle.Changes.Count);
            BsyncCheck.Equal(new BsyncPublishResult(1, 0, 0), changed);
            BsyncCheck.True(Single(next.Changes).Version > page.Changes[0].Version);
            BsyncCheck.Equal("changed", next.Changes[0].Document.Title);
        }),

        new("Authority B3 I10: replacing a scope writes changes, keeps unchanged documents and tombstones the ones no longer listed, without a reset", BsyncAuthorityCapabilities.Publisher, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            var publisher = authority.Publisher!;
            var scope = BsyncCallContext.Anonymous.Scope;

            var built = await publisher.ReplaceScopeAsync(scope, [Doc("a", "1"), Doc("b", "1"), Doc("c", "1")]);
            var checkpoint = (await PullAllFrom(client, BsyncCheckpoint.Start)).Checkpoint;
            var rebuilt = await publisher.ReplaceScopeAsync(scope, [Doc("a", "1"), Doc("b", "2")]);
            var (changes, _) = await PullAllFrom(client, checkpoint);
            var unchanged = await publisher.ReplaceScopeAsync(scope, [Doc("a", "1"), Doc("b", "2")]);

            BsyncCheck.Equal(new BsyncPublishResult(3, 0, 0), built);
            BsyncCheck.Equal(new BsyncPublishResult(1, 1, 1), rebuilt);
            BsyncCheck.Sequence(["b=2:False", "c=1:True"], changes.Select(c => $"{c.Document.Id}={c.Document.Title}:{c.Document.Deleted}").Order(StringComparer.Ordinal));
            BsyncCheck.Equal(new BsyncPublishResult(0, 2, 0), unchanged);
        }),

        new("Authority B3: replacing a scope with a document listed twice is refused with ArgumentException and changes nothing", BsyncAuthorityCapabilities.Publisher, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            var publisher = authority.Publisher!;
            var scope = BsyncCallContext.Anonymous.Scope;
            await publisher.ReplaceScopeAsync(scope, [Doc("a", "1"), Doc("b", "1")]);
            var before = await PullAll(client);

            await Catch<ArgumentException>(() => publisher.ReplaceScopeAsync(scope, [Doc("c", "1"), Doc("a", "2"), Doc("a", "3")]));
            var after = await PullAll(client);

            BsyncCheck.Sequence(before.Select(c => $"{c.Document.Id}={c.Document.Title}@{c.Version}"), after.Select(c => $"{c.Document.Id}={c.Document.Title}@{c.Version}"));
        }),

        new("Authority B3 I05: a publisher write is a new version, so a replica's edit based on the older one conflicts", BsyncAuthorityCapabilities.Publisher, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            var v1 = (await Push(client, Op("o1", "a", null, "replica")))[0].Version;

            await authority.Publisher!.UpsertAsync(BsyncCallContext.Anonymous.Scope, Doc("a", "back office"));
            var stale = (await Push(client, Op("o2", "a", v1, "replica edit")))[0];

            BsyncCheck.Equal(BsyncPushOutcomeKind.Conflict, stale.Kind);
            BsyncCheck.Equal("back office", stale.Document!.Title);
        }),

        new("Authority B3 I05: a publisher write of changed content gets a timestamp after the stored one, also when it was given the stored or an older one", BsyncAuthorityCapabilities.Publisher, async driver =>
        {
            // A server read-modify-publish writes back the timestamp it read: the new version must not carry it, or an editor
            // holding the old revision (conditional saves compare timestamps) would take the new version for its own base.
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            var publisher = authority.Publisher!;
            var scope = BsyncCallContext.Anonymous.Scope;
            await Push(client, Op("o1", "a", null, "replica", wall: Now + 10));
            var read = Single(await PullAll(client)).Document;

            async Task<BsyncHlcTimestamp> Stored() => Single(await PullAll(client)).Document.UpdatedAt;

            var rewritten = await publisher.UpsertAsync(scope, new BsyncConformanceDocument { Id = "a", Title = "back office", UpdatedAt = read.UpdatedAt });
            var afterRewrite = await Stored();
            var older = await publisher.UpsertAsync(scope, Doc("a", "older stamp", wall: Now - 100));
            var afterOlder = await Stored();
            var unchanged = await publisher.UpsertAsync(scope, Doc("a", "older stamp", wall: Now - 200));
            var afterUnchanged = await Stored();
            var defaulted = await publisher.UpsertAsync(scope, new BsyncConformanceDocument { Id = "a", Title = "default stamp" });
            var afterDefault = await Stored();
            var later = new BsyncHlcTimestamp(Now + 60_000, 0, "n");
            await publisher.UpsertAsync(scope, new BsyncConformanceDocument { Id = "a", Title = "later stamp", UpdatedAt = later });
            var afterLater = await Stored();
            await publisher.DeleteAsync(scope, "a");
            var tombstone = await Stored();

            BsyncCheck.Equal(new BsyncPublishResult(1, 0, 0), rewritten);
            BsyncCheck.True(afterRewrite > read.UpdatedAt);
            BsyncCheck.Equal(new BsyncPublishResult(1, 0, 0), older);
            BsyncCheck.True(afterOlder > afterRewrite);
            BsyncCheck.Equal(new BsyncPublishResult(0, 1, 0), unchanged); // the timestamp alone is no change
            BsyncCheck.Equal(afterOlder, afterUnchanged);
            BsyncCheck.Equal(new BsyncPublishResult(1, 0, 0), defaulted);
            BsyncCheck.True(afterDefault > afterOlder);
            BsyncCheck.Equal(later, afterLater); // a later timestamp is kept
            BsyncCheck.True(tombstone > later);
        }),

        new("Authority B3 I12: a publisher does not keep a timestamp further ahead than the clock skew allows: the document is stamped as without one, and later publisher stamps stay near the clock", BsyncAuthorityCapabilities.Publisher, async driver =>
        {
            // Kept as given, the stamp also moved the publisher clock that every later publisher write follows: every one of
            // them was stamped as far ahead, and a replica's edit of such a document was refused with clock-skew.
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            var publisher = authority.Publisher!;
            var scope = BsyncCallContext.Anonymous.Scope;
            var bound = Now + (long)TimeSpan.FromMinutes(5).TotalMilliseconds;
            var far = new BsyncHlcTimestamp(Now + (long)TimeSpan.FromDays(365).TotalMilliseconds, 0, "n");

            var created = await publisher.UpsertAsync(scope, new BsyncConformanceDocument { Id = "a", Title = "one", UpdatedAt = far });
            await publisher.UpsertAsync(scope, new BsyncConformanceDocument { Id = "a", Title = "two", UpdatedAt = far });
            await publisher.UpsertAsync(scope, new BsyncConformanceDocument { Id = "b", Title = "max", UpdatedAt = new BsyncHlcTimestamp(BsyncHlcTimestamp.MaxWallTime, 0, "n") });
            await publisher.UpsertAsync(scope, Doc("b", "changed"));
            await publisher.UpsertAsync(scope, new BsyncConformanceDocument { Id = "c", Title = "unstamped" });
            var feed = await PullAll(client);
            var edited = (await Push(client, Op("o1", "a", feed.Single(c => c.Document.Id == "a").Version, "replica edit")))[0];

            BsyncCheck.Equal(new BsyncPublishResult(1, 0, 0), created);
            BsyncCheck.Equal("two", feed.Single(c => c.Document.Id == "a").Document.Title);
            BsyncCheck.Equal("changed", feed.Single(c => c.Document.Id == "b").Document.Title);
            BsyncCheck.True(feed.All(c => c.Document.UpdatedAt.WallTime <= bound));
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, edited.Kind);
        }),

        new("Authority B3 I10: deleting writes one tombstone; deleting an absent or deleted document changes nothing", BsyncAuthorityCapabilities.Publisher, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var client = authority.Connect(BsyncCallContext.Anonymous);
            var publisher = authority.Publisher!;
            var scope = BsyncCallContext.Anonymous.Scope;
            await publisher.UpsertAsync(scope, Doc("a", "x"));

            var absent = await publisher.DeleteAsync(scope, "missing");
            var deleted = await publisher.DeleteAsync(scope, "a");
            var twice = await publisher.DeleteAsync(scope, "a");
            var feed = await PullAll(client);

            BsyncCheck.Equal(BsyncPublishResult.None, absent);
            BsyncCheck.Equal(new BsyncPublishResult(0, 0, 1), deleted);
            BsyncCheck.Equal(new BsyncPublishResult(0, 1, 0), twice);
            BsyncCheck.True(Single(feed).Document.Deleted);
            BsyncCheck.Equal("x", feed[0].Document.Title);
        }),

        new("Authority B3 I07: a fan-out writes one copy per scope, and republishing it adds nothing", BsyncAuthorityCapabilities.Publisher | BsyncAuthorityCapabilities.ScopeIsolation, async driver =>
        {
            await using var authority = await CreateAsync(driver);
            var publisher = authority.Publisher!;

            var first = await publisher.PublishAsync(Doc("menu", "today"), ["tenant-a", "tenant-b"]);
            var again = await publisher.PublishAsync(Doc("menu", "today"), ["tenant-b", "tenant-a"]);
            var inA = await authority.Connect(Caller("tenant-a")).PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));
            var inB = await authority.Connect(Caller("tenant-b")).PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));
            var inC = await authority.Connect(Caller("tenant-c")).PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));

            BsyncCheck.Equal(new BsyncPublishResult(2, 0, 0), first);
            BsyncCheck.Equal(new BsyncPublishResult(0, 2, 0), again);
            BsyncCheck.Equal("today", Single(inA.Changes).Document.Title);
            BsyncCheck.Equal("today", Single(inB.Changes).Document.Title);
            BsyncCheck.Equal(0, inC.Changes.Count);
        }),

        new("Authority ADR-014: a write handler that publishes other documents into its own scope commits them with the push, at versions of their own; publishing a document of its own push rejects that operation", BsyncAuthorityCapabilities.Publisher | BsyncAuthorityCapabilities.WriteHandler, async driver =>
        {
            // The database authorities issued the push's versions from a copy of the feed's sequence, written only at the end,
            // while the publisher read the stored one: both used the same versions.
            IBsyncPublisher<BsyncConformanceDocument>? publisher = null;
            var handler = new Handler(async (write, cancellationToken) =>
            {
                var target = write.Submitted.Title == "publish b" ? "b" : "sibling-" + write.Operation.DocumentId;
                await publisher!.UpsertAsync(write.Caller.Scope, Doc(target, "projected " + write.Operation.DocumentId), write.Transaction, cancellationToken).ConfigureAwait(false);
                return BsyncWriteDecision<BsyncConformanceDocument>.Accept(write.Submitted);
            });
            await using var authority = await CreateAsync(driver, writeHandler: handler);
            publisher = authority.Publisher!;
            var client = authority.Connect(BsyncCallContext.Anonymous);

            var first = await Push(client, Op("o1", "a", null, "one"), Op("o2", "b", null, "two"), Op("o3", "c", null, "publish b"));
            var later = (await Push(client, Op("o4", "d", null, "three")))[0];
            var published = await publisher.UpsertAsync(BsyncCallContext.Anonymous.Scope, Doc("e", "outside"));
            var feed = await PullAll(client);

            BsyncCheck.Sequence(["Accepted", "Accepted", "Rejected"], first.Select(o => o.Kind.ToString()));
            BsyncCheck.Equal(BsyncPushErrorCodes.ServerError, first[2].ErrorCode);
            BsyncCheck.Equal(new BsyncPublishResult(1, 0, 0), published);
            BsyncCheck.Sequence(["a", "b", "d", "e", "sibling-a", "sibling-b", "sibling-d"], feed.Select(c => c.Document.Id).Order(StringComparer.Ordinal));
            BsyncCheck.Equal(feed.Count, feed.Select(c => c.Version).Distinct().Count());
            BsyncCheck.Equal("two", feed.Single(c => c.Document.Id == "b").Document.Title);
            BsyncCheck.Equal("projected a", feed.Single(c => c.Document.Id == "sibling-a").Document.Title);
            BsyncCheck.True(later.Version > first.Take(2).Max(o => o.Version!.Value));
            BsyncCheck.True(feed.Single(c => c.Document.Id == "sibling-d").Version > first.Take(2).Max(o => o.Version!.Value));
            BsyncCheck.True(feed.Single(c => c.Document.Id == "e").Version > feed.Where(c => c.Document.Id != "e").Max(c => c.Version));
        }),

        new("Authority C1 B3: reader ids that are not valid ids (empty, null) are ignored: a write stores the others, and republishing unchanged content keeps its version", BsyncAuthorityCapabilities.Membership | BsyncAuthorityCapabilities.Publisher, async driver =>
        {
            // SQL Server compared the stored readers with every reader the callback named, so such a document was written
            // again by every upsert and rebuild; the in-memory authority failed the write on a null id.
            await using var authority = await CreateAsync(driver, membership: true);
            var alice = authority.Connect(User("alice"));
            var publisher = authority.Publisher!;
            var scope = BsyncCallContext.Anonymous.Scope;

            var pushed = (await Push(alice, Op("o1", "a", null, "x|alice,<empty>,<null>")))[0];
            var first = await publisher.UpsertAsync(scope, Doc("p", "y|alice,<empty>,<null>"));
            var pulled = await PullAll(alice);
            var again = await publisher.UpsertAsync(scope, Doc("p", "y|alice,<empty>,<null>"));
            var rebuilt = await publisher.ReplaceScopeAsync(scope, [Doc("a", "x|alice,<empty>,<null>"), Doc("p", "y|alice,<empty>,<null>")]);
            var after = await PullAll(alice);

            // A caller whose principal key is empty reads nothing (a host may refuse it before the authority: 401).
            int nobody;
            try
            {
                nobody = (await PullAll(authority.Connect(User("")))).Count;
            }
            catch (BsyncTransportException)
            {
                nobody = 0;
            }

            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, pushed.Kind);
            BsyncCheck.Equal(new BsyncPublishResult(1, 0, 0), first);
            BsyncCheck.Sequence(["a", "p"], pulled.Select(c => c.Document.Id).Order(StringComparer.Ordinal));
            BsyncCheck.Equal(new BsyncPublishResult(0, 1, 0), again);
            BsyncCheck.Equal(new BsyncPublishResult(0, 2, 0), rebuilt);
            BsyncCheck.Sequence(pulled.Select(c => c.Version).Order(), after.Select(c => c.Version).Order());
            BsyncCheck.Equal(0, nobody);
        }),

        new("Authority C1 I07 I08: with read membership a caller's pages are full and hold only what it may read", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(driver, membership: true);
            var writer = authority.Connect(User("writer"));
            for (var i = 0; i < 30; i++)
            {
                await Push(writer, Op($"o{i}", $"d{i:00}", null, i % 3 == 0 ? "x|writer,alice" : "x|writer,bob"));
            }

            var alice = authority.Connect(User("alice"));
            var seen = new List<string>();
            var checkpoint = BsyncCheckpoint.Start;
            BsyncPullResult<BsyncConformanceDocument> page;
            do
            {
                page = await alice.PullAsync(WithRemovals(checkpoint, 4));
                BsyncCheck.True(page.HasMore ? page.Changes.Count == 4 : page.Changes.Count <= 4);
                seen.AddRange(page.Changes.Select(c => c.Document.Id));
                checkpoint = page.Checkpoint;
            }
            while (page.HasMore);

            BsyncCheck.Sequence(Enumerable.Range(0, 30).Where(i => i % 3 == 0).Select(i => $"d{i:00}"), seen.Order(StringComparer.Ordinal));
        }),

        new("Authority C1 I10 I14: revoking read access is a removal for replicas that ask for it, and scope-changed for others", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(driver, membership: true);
            var alice = authority.Connect(User("alice"));
            var bob = authority.Connect(User("bob"));
            var v1 = (await Push(alice, Op("o1", "shared", null, "x|alice,bob")))[0].Version;
            var bobs = (await bob.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10))).Checkpoint;

            await Push(alice, Op("o2", "shared", v1, "y|alice"));
            var removal = await bob.PullAsync(WithRemovals(bobs, 10));
            var legacy = await Catch<BsyncResetRequiredException>(() => bob.PullAsync(new BsyncPullRequest(bobs, 10)));
            var alices = await alice.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10));
            var fresh = await bob.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10));

            BsyncCheck.Equal(0, removal.Changes.Count);
            BsyncCheck.Sequence(["shared"], removal.Removals ?? []);
            BsyncCheck.True(removal.Features?.Contains(BsyncFeatures.Removals) == true);
            BsyncCheck.Equal(BsyncResetReasons.ScopeChanged, legacy.Reason);
            BsyncCheck.Equal("y|alice", Single(alices.Changes).Document.Title);
            BsyncCheck.Equal(0, fresh.Changes.Count + (fresh.Removals?.Count ?? 0)); // a snapshot never mentions what bob cannot see
        }),

        new("Authority C1 I10 I14: a checkpoint issued for an empty feed still gets a removal for a document the replica wrote itself and then lost", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(driver, membership: true);
            var alice = authority.Connect(User("alice"));
            var bob = authority.Connect(User("bob"));
            var empty = await bob.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10));
            var v1 = (await Push(bob, Op("o1", "shared", null, "x|alice,bob")))[0].Version;

            await Push(alice, Op("o2", "shared", v1, "y|alice"));
            var removal = await bob.PullAsync(WithRemovals(empty.Checkpoint, 10));
            var legacy = await Catch<BsyncResetRequiredException>(() => bob.PullAsync(new BsyncPullRequest(empty.Checkpoint, 10)));

            BsyncCheck.Equal(0, empty.Changes.Count);
            BsyncCheck.True(!empty.Checkpoint.IsStart);
            BsyncCheck.Equal(0, removal.Changes.Count);
            BsyncCheck.Sequence(["shared"], removal.Removals ?? []);
            BsyncCheck.Equal(BsyncResetReasons.ScopeChanged, legacy.Reason);
        }),

        new("Authority C1 I07: with read membership CanRead only filters; a member it refuses learns nothing about a document it never held", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            // Staff notes are for alice only, whatever bob's membership says: bob is a reader but CanRead refuses him.
            await using var authority = await CreateAsync(driver, membership: true, canRead: static (caller, document) =>
                !document.Title.StartsWith("staff", StringComparison.Ordinal) || caller.Principal.FindFirst(ClaimTypes.Name)?.Value == "alice");
            var alice = authority.Connect(User("alice"));
            var bob = authority.Connect(User("bob"));
            await Push(alice, Op("o0", "open", null, "x|alice,bob"));
            var snapshot = await bob.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10));

            var v1 = (await Push(alice, Op("o1", "staff-note", null, "staff 1|alice,bob")))[0].Version;
            var v2 = (await Push(alice, Op("o2", "staff-note", v1, "staff 2|alice,bob")))[0].Version;
            var incremental = await bob.PullAsync(WithRemovals(snapshot.Checkpoint, 10));
            var legacy = await bob.PullAsync(new BsyncPullRequest(snapshot.Checkpoint, 10));
            await Push(alice, Op("o3", "staff-note", v2, "staff 3|alice,bob"));
            var later = await bob.PullAsync(WithRemovals(incremental.Checkpoint, 10));
            var fresh = await bob.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10));

            BsyncCheck.Equal("open", Single(snapshot.Changes).Document.Id);
            foreach (var page in new[] { incremental, legacy, later })
            {
                // No change, no removal and no scope-changed: nothing names the document or its writes.
                BsyncCheck.Equal(0, page.Changes.Count + (page.Removals?.Count ?? 0));
            }

            BsyncCheck.Sequence(["open"], fresh.Changes.Select(c => c.Document.Id));
            BsyncCheck.Equal(0, fresh.Removals?.Count ?? 0);
        }),

        new("Authority C1 I07 I10: a read rule on content belongs in the readers: a write that makes a document its author's only is a removal for the others, and sharing it again brings it back", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            // Drafts are for their author only: the readers say so, so the authority knows who loses the document.
            await using var authority = await CreateAsync(driver, membership: true);
            var alice = authority.Connect(User("alice"));
            var bob = authority.Connect(User("bob"));
            var v1 = (await Push(alice, Op("o1", "shared", null, "x|alice,bob")))[0].Version;
            var bobs = (await bob.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10))).Checkpoint;

            var v2 = (await Push(alice, Op("o2", "shared", v1, "draft|alice")))[0].Version;
            var removal = await bob.PullAsync(WithRemovals(bobs, 10));
            var legacy = await Catch<BsyncResetRequiredException>(() => bob.PullAsync(new BsyncPullRequest(bobs, 10)));
            var fresh = await bob.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10));

            await Push(alice, Op("o3", "shared", v2, "y|alice,bob"));
            var back = await bob.PullAsync(WithRemovals(removal.Checkpoint, 10));

            BsyncCheck.Equal(0, removal.Changes.Count);
            BsyncCheck.Sequence(["shared"], removal.Removals ?? []);
            BsyncCheck.Equal(BsyncResetReasons.ScopeChanged, legacy.Reason);
            BsyncCheck.Equal(0, fresh.Changes.Count + (fresh.Removals?.Count ?? 0)); // a snapshot never mentions what bob cannot see
            BsyncCheck.Equal("y|alice,bob", Single(back.Changes).Document.Title);
        }),

        new("Authority C1 I10 I14: a snapshot read in several pages skips rows revoked before it began, and still removes what it sent before a revocation", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(driver, membership: true);
            var alice = authority.Connect(User("alice"));
            var bob = authority.Connect(User("bob"));
            var versions = new Dictionary<string, long?>(StringComparer.Ordinal);
            for (var i = 0; i < 5; i++)
            {
                versions[$"d{i}"] = (await Push(alice, Op($"o{i}", $"d{i}", null, "x|alice,bob")))[0].Version;
            }

            // Revoked before any snapshot below begins: on bob's third page, after the documents he can still read.
            versions["d4"] = (await Push(alice, Op("r4", "d4", versions["d4"], "y|alice")))[0].Version;

            async Task<(List<string> Seen, List<string> Removed)> Snapshot(bool removals, string? revokeAfterFirstPage)
            {
                var seen = new List<string>();
                var removed = new List<string>();
                var checkpoint = BsyncCheckpoint.Start;
                for (var pages = 0; pages < 20; pages++)
                {
                    var page = await bob.PullAsync(removals ? WithRemovals(checkpoint, 2) : new BsyncPullRequest(checkpoint, 2));
                    seen.AddRange(page.Changes.Select(c => c.Document.Id));
                    removed.AddRange(page.Removals ?? []);
                    checkpoint = page.Checkpoint;
                    if (pages == 0 && revokeAfterFirstPage is { } id)
                    {
                        versions[id] = (await Push(alice, Op($"r-{id}", id, versions[id], "z|alice")))[0].Version;
                    }

                    if (!page.HasMore)
                    {
                        return (seen, removed);
                    }
                }

                throw new BsyncConformanceFailure("The snapshot did not end after 20 pages.");
            }

            // A replica without removals finishes its snapshot instead of resetting on a row it never got.
            var legacy = await Snapshot(removals: false, revokeAfterFirstPage: null);
            BsyncCheck.Sequence(["d0", "d1", "d2", "d3"], legacy.Seen.Order(StringComparer.Ordinal));

            // A document the snapshot already sent and that is revoked before it ends is still removed.
            var current = await Snapshot(removals: true, revokeAfterFirstPage: "d0");
            BsyncCheck.True(current.Seen.Contains("d0"));
            BsyncCheck.Sequence(["d0"], current.Removed);

            // Without removals that revocation is scope-changed, as it is after a snapshot.
            var reset = await Catch<BsyncResetRequiredException>(() => Snapshot(removals: false, revokeAfterFirstPage: "d1"));
            BsyncCheck.Equal(BsyncResetReasons.ScopeChanged, reset.Reason);
        }),

        new("Authority C1 I07: a non-reader cannot write or see a document; regranting brings it back", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(driver, membership: true);
            var alice = authority.Connect(User("alice"));
            var bob = authority.Connect(User("bob"));
            var v1 = (await Push(alice, Op("o1", "doc", null, "x|alice")))[0].Version;
            var bobs = (await bob.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10))).Checkpoint;

            var refused = (await Push(bob, Op("b1", "doc", v1, "hijack|bob")))[0];
            var v2 = (await Push(alice, Op("o2", "doc", v1, "x|alice,bob")))[0].Version;
            var granted = await bob.PullAsync(WithRemovals(bobs, 10));
            var edit = (await Push(bob, Op("b2", "doc", v2, "edited by bob|alice,bob")))[0];

            BsyncCheck.Equal(BsyncPushOutcomeKind.Rejected, refused.Kind);
            BsyncCheck.Equal(BsyncPushErrorCodes.Forbidden, refused.ErrorCode);
            BsyncCheck.Null(refused.Document);
            BsyncCheck.Equal("x|alice,bob", Single(granted.Changes).Document.Title);
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, edit.Kind);
        }),

        new("Authority C1 I07: a checkpoint of one principal is not resumed for another", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(driver, membership: true);
            var alice = authority.Connect(User("alice"));
            await Push(alice, Op("o1", "doc", null, "x|alice,bob"));
            var alices = (await alice.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10))).Checkpoint;

            await BsyncCheck.Throws<BsyncResetRequiredException>(() => authority.Connect(User("bob")).PullAsync(WithRemovals(alices, 10)));
        }),

        new("Authority C1 I07: principal keys are compared ordinally; principals that differ only by case or a trailing space are distinct readers", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(driver, membership: true);
            var alice = authority.Connect(User("alice"));
            var upper = authority.Connect(User("Alice"));
            var spaced = authority.Connect(User("alice "));
            var v1 = (await Push(alice, Op("o1", "doc", null, "x|alice")))[0].Version;
            var own = (await Push(upper, Op("u1", "own", null, "y|Alice")))[0];

            var refused = (await Push(upper, Op("u2", "doc", v1, "hijack|Alice")))[0];
            var refusedSpaced = (await Push(spaced, Op("s1", "doc", v1, "hijack|alice ")))[0];
            var alices = await alice.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10));
            var uppers = await upper.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10));
            var spaceds = await spaced.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10));

            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, own.Kind);
            BsyncCheck.Equal(BsyncPushErrorCodes.Forbidden, refused.ErrorCode);
            BsyncCheck.Equal(BsyncPushErrorCodes.Forbidden, refusedSpaced.ErrorCode);
            BsyncCheck.Equal("x|alice", Single(alices.Changes).Document.Title);
            BsyncCheck.Equal("y|Alice", Single(uppers.Changes).Document.Title);
            BsyncCheck.Equal(0, spaceds.Changes.Count);
        }),

        new("Authority C1 I07: the scope and the principal are bound into a checkpoint as separate parts", BsyncAuthorityCapabilities.Membership, async driver =>
        {
            await using var authority = await CreateAsync(driver, membership: true);
            var c = authority.Connect(User("c", scope: "ab"));
            await Push(c, Op("o1", "doc", null, "x|c"));
            var issued = (await c.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10))).Checkpoint;

            // Scope "ab" with principal "c" and scope "a" with principal "bc" spell the same text when simply joined.
            await BsyncCheck.Throws<BsyncResetRequiredException>(() => authority.Connect(User("bc", scope: "a")).PullAsync(WithRemovals(issued, 10)));
        }),

        new("Authority C1: a subscription reads its bucket only; parameters are authorized, caller-bound rules use the caller, no subscription reads nothing", BsyncAuthorityCapabilities.Rules, async driver =>
        {
            await using var authority = await CreateAsync(driver, rules: true);
            var alice = authority.Connect(User("alice", projects: ["p1"]));
            await Push(alice, Op("o1", "a", null, "x|p1|alice"));
            await Push(alice, Op("o2", "b", null, "x|p1|carol"));
            await Push(authority.Connect(User("carol", projects: ["p2"])), Op("o3", "c", null, "x|p2|alice"));

            var project = await alice.PullAsync(Subscribed(BsyncCheckpoint.Start, new BsyncSubscription("project", "p1")));
            var mine = await alice.PullAsync(Subscribed(BsyncCheckpoint.Start, new BsyncSubscription("mine")));
            var none = await alice.PullAsync(WithRemovals(BsyncCheckpoint.Start, 10));
            var other = await Catch<BsyncTransportException>(() => alice.PullAsync(Subscribed(BsyncCheckpoint.Start, new BsyncSubscription("project", "p2"))));
            var impersonated = await Catch<BsyncTransportException>(() => alice.PullAsync(Subscribed(BsyncCheckpoint.Start, new BsyncSubscription("mine", "carol"))));

            BsyncCheck.Sequence(["a", "b"], project.Changes.Select(c => c.Document.Id).Order(StringComparer.Ordinal));
            BsyncCheck.Sequence(["a", "c"], mine.Changes.Select(c => c.Document.Id).Order(StringComparer.Ordinal));
            BsyncCheck.Equal(0, none.Changes.Count);
            BsyncCheck.True(none.Features?.Contains(BsyncFeatures.Rules) == true);
            BsyncCheck.Equal(BsyncErrorCodes.Forbidden, other.ErrorCode);
            BsyncCheck.Equal(BsyncErrorCodes.Forbidden, impersonated.ErrorCode);
        }),

        new("Authority C1: a document that leaves one subscription but stays in another is not removed; leaving a subscription evicts what no other holds, also what left it unseen", BsyncAuthorityCapabilities.Rules, async driver =>
        {
            await using var authority = await CreateAsync(driver, rules: true);
            var alice = authority.Connect(User("alice", projects: ["p1", "p2"]));
            var p1 = new BsyncSubscription("project", "p1");
            var mine = new BsyncSubscription("mine");
            var shared = (await Push(alice, Op("o1", "shared", null, "x|p1|alice")))[0].Version;
            var only = (await Push(alice, Op("o2", "only", null, "x|p1|bob")))[0].Version;
            await Push(alice, Op("o3", "stays", null, "x|p1|bob"));
            var since = (await alice.PullAsync(Subscribed(BsyncCheckpoint.Start, p1, mine))).Checkpoint;

            await Push(alice, Op("o4", "shared", shared, "y|p2|alice"));
            await Push(alice, Op("o5", "only", only, "y|p2|bob"));
            var moved = await alice.PullAsync(Subscribed(since, p1, mine));
            var leaving = await alice.PullAsync(Subscribed(BsyncCheckpoint.Start, p1, mine) with { Leaving = true });
            var unseen = await alice.PullAsync(Subscribed(since, p1, mine) with { Leaving = true });

            BsyncCheck.Sequence(["only"], moved.Removals ?? []);
            BsyncCheck.Equal(0, moved.Changes.Count);
            BsyncCheck.Sequence(["only", "stays"], (leaving.Removals ?? []).Order(StringComparer.Ordinal));
            BsyncCheck.Equal(0, leaving.Changes.Count);

            // From the checkpoint before the move: "only" left p1 unseen, and leaving still evicts it.
            BsyncCheck.Sequence(["only", "stays"], (unseen.Removals ?? []).Order(StringComparer.Ordinal));
            BsyncCheck.Equal(0, unseen.Changes.Count);
        }),

        new("Authority C1 I07: with sync rules CanRead only filters; a caller it refuses learns nothing about a document of its subscriptions it never held", BsyncAuthorityCapabilities.Rules, async driver =>
        {
            // Staff notes are for carol only, whatever buckets they are in.
            await using var authority = await CreateAsync(driver, rules: true, canRead: static (caller, document) =>
                !document.Title.StartsWith("staff", StringComparison.Ordinal) || caller.Principal.FindFirst(ClaimTypes.Name)?.Value == "carol");
            var alice = authority.Connect(User("alice", projects: ["p1"]));
            var carol = authority.Connect(User("carol", projects: ["p1"]));
            var p1 = new BsyncSubscription("project", "p1");
            var mine = new BsyncSubscription("mine");
            await Push(alice, Op("o0", "open", null, "x|p1|alice"));
            var project = await alice.PullAsync(Subscribed(BsyncCheckpoint.Start, p1, mine));
            var own = await alice.PullAsync(Subscribed(BsyncCheckpoint.Start, mine, p1));

            // In both of alice's subscriptions (project p1, owner alice), never readable by her.
            var v1 = (await Push(carol, Op("o1", "staff-note", null, "staff 1|p1|alice")))[0].Version;
            await Push(carol, Op("o2", "staff-note", v1, "staff 2|p1|alice"));
            var projectAfter = await alice.PullAsync(Subscribed(project.Checkpoint, p1, mine));
            var ownAfter = await alice.PullAsync(Subscribed(own.Checkpoint, mine, p1));

            BsyncCheck.Equal("open", Single(project.Changes).Document.Id);
            BsyncCheck.Equal("open", Single(own.Changes).Document.Id);
            BsyncCheck.Equal(0, projectAfter.Changes.Count + (projectAfter.Removals?.Count ?? 0));
            BsyncCheck.Equal(0, ownAfter.Changes.Count + (ownAfter.Removals?.Count ?? 0));
        }),

        new("Authority C1: writes need a bucket the caller may hold, before and after the write", BsyncAuthorityCapabilities.Rules, async driver =>
        {
            await using var authority = await CreateAsync(driver, rules: true);
            var alice = authority.Connect(User("alice", projects: ["p1"]));
            var bob = authority.Connect(User("bob"));
            var v1 = (await Push(alice, Op("o1", "doc", null, "x|p1|carol")))[0].Version;

            var outsider = (await Push(bob, Op("b1", "doc", v1, "hijack|p1|bob")))[0];
            var foreign = (await Push(alice, Op("o2", "new", null, "x|p9|carol")))[0];
            var own = (await Push(bob, Op("b2", "bobs", null, "x||bob")))[0];
            var moved = (await Push(alice, Op("o3", "doc", v1, "x|p9|carol")))[0];

            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (outsider.Kind, outsider.ErrorCode));
            BsyncCheck.Null(outsider.Document);
            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (foreign.Kind, foreign.ErrorCode));
            BsyncCheck.Equal(BsyncPushOutcomeKind.Accepted, own.Kind);
            BsyncCheck.Equal((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (moved.Kind, moved.ErrorCode));
        }),

        new("Authority C1 P3: a rules commit names the buckets it touched, which hint streams resolve from the subscriptions they name; subscriptions the caller may not hold are ignored", BsyncAuthorityCapabilities.Rules, async driver =>
        {
            await using var authority = await CreateAsync(driver, rules: true);
            if (authority.Authority is not IBsyncCommitNotifier notifier)
            {
                return; // an authority that announces no commits has no hint streams
            }

            var commits = new List<IReadOnlyCollection<string>>();
            notifier.Committed += commit =>
            {
                // Commits announced without principals (another instance, a publisher) wake every stream; not asserted here.
                if (commit.Principals is { } principals)
                {
                    lock (commits)
                    {
                        commits.Add([.. principals]);
                    }
                }
            };
            var aliceCaller = User("alice", projects: ["p1"]);
            var alice = authority.Connect(aliceCaller);
            var carol = authority.Connect(User("carol", projects: ["p2"]));

            var p1 = notifier.HintPrincipals(aliceCaller, [new BsyncSubscription("project", "p1")]);
            var mine = notifier.HintPrincipals(aliceCaller, [new BsyncSubscription("mine")]);
            var refused = notifier.HintPrincipals(aliceCaller, [new BsyncSubscription("project", "p2"), new BsyncSubscription("mine", "carol")]);
            var none = notifier.HintPrincipals(aliceCaller, []);
            var v1 = (await Push(alice, Op("o1", "a", null, "x|p1|carol")))[0].Version;
            await Push(carol, Op("o2", "b", null, "x|p2|carol"));
            await Push(alice, Op("o3", "a", v1, "y|p1|alice"));

            BsyncCheck.Null(notifier.HintPrincipal(aliceCaller)); // a stream that names no subscriptions hears every commit
            BsyncCheck.Equal(1, p1?.Count);
            BsyncCheck.Equal(1, mine?.Count);
            BsyncCheck.Equal(0, refused?.Count);
            BsyncCheck.Equal(0, none?.Count);
            List<IReadOnlyCollection<string>> heard;
            lock (commits)
            {
                heard = [.. commits];
            }

            BsyncCheck.Equal(3, heard.Count);
            BsyncCheck.Sequence([true, false, true], heard.Select(principals => principals.Intersect(p1!, StringComparer.Ordinal).Any()));
            BsyncCheck.Sequence([false, false, true], heard.Select(principals => principals.Intersect(mine!, StringComparer.Ordinal).Any()));
        }),

        new("Authority C1: a checkpoint of one subscription is not resumed for another", BsyncAuthorityCapabilities.Rules, async driver =>
        {
            await using var authority = await CreateAsync(driver, rules: true);
            var alice = authority.Connect(User("alice", projects: ["p1", "p2"]));
            await Push(alice, Op("o1", "doc", null, "x|p1,p2|alice"));
            var p1 = (await alice.PullAsync(Subscribed(BsyncCheckpoint.Start, new BsyncSubscription("project", "p1")))).Checkpoint;

            await BsyncCheck.Throws<BsyncResetRequiredException>(() => alice.PullAsync(Subscribed(p1, new BsyncSubscription("project", "p2"))));
        }),

        new("Authority C1 T32: leaving from a checkpoint older than the retention horizon resets; from a current one it evicts", BsyncAuthorityCapabilities.Rules | BsyncAuthorityCapabilities.Retention, async driver =>
        {
            await using var authority = await CreateAsync(driver, rules: true);
            var caller = User("alice", projects: ["p1"]);
            var alice = authority.Connect(caller);
            var p1 = new BsyncSubscription("project", "p1");
            var doc = (await Push(alice, Op("o1", "doc", null, "x|p1|bob")))[0].Version!.Value;
            await Push(alice, Op("o2", "kept", null, "x|p1|bob"));
            var since = (await alice.PullAsync(Subscribed(BsyncCheckpoint.Start, p1))).Checkpoint;
            var current = await PullLeaving(alice, since, p1);

            // "doc" is deleted and its tombstone purged before the replica saw it: only a resnapshot can evict it.
            var deleted = (await Push(alice, new BsyncPushOperation<BsyncConformanceDocument>("o3", "doc", doc, Tombstone("doc", "x|p1|bob"))))[0].Version!.Value;
            await authority.PurgeTombstonesAsync(caller.Scope, deleted);
            var expired = await Catch<BsyncResetRequiredException>(() => alice.PullAsync(Subscribed(since, p1) with { Leaving = true }));
            var never = await PullLeaving(alice, BsyncCheckpoint.Start, p1);

            BsyncCheck.Sequence(["doc", "kept"], current.Order(StringComparer.Ordinal));
            BsyncCheck.Equal(BsyncResetReasons.Expired, expired.Reason);
            BsyncCheck.Sequence(["kept"], never);
        }),
    ];

    /// <summary>The cases a driver with <paramref name="capabilities"/> can run.</summary>
    public static IEnumerable<BsyncAuthorityConformanceCase> CasesFor(BsyncAuthorityCapabilities capabilities) =>
        Cases.Where(c => (c.Requires & ~capabilities) == 0);

    private static Task<BsyncAuthorityUnderTest> CreateAsync(
        IBsyncAuthorityConformanceDriver driver,
        Func<BsyncCallContext, BsyncPushOperation<BsyncConformanceDocument>, BsyncConformanceDocument?, string?>? validator = null,
        Func<BsyncCallContext, BsyncConformanceDocument, bool>? canRead = null,
        Func<BsyncCallContext, string>? scopeFingerprint = null,
        bool membership = false,
        Func<BsyncCallContext, BsyncReaderChange<BsyncConformanceDocument>, bool>? canChangeReaders = null,
        int? maxDocumentBytes = null,
        int? maxPageBytes = null,
        bool rules = false,
        IBsyncWriteHandler<BsyncConformanceDocument>? writeHandler = null) =>
        driver.CreateAsync(new BsyncAuthorityConformanceOptions
        {
            WriteHandler = writeHandler,
            MaxDocumentBytes = maxDocumentBytes,
            MaxPageBytes = maxPageBytes,
            CanChangeReaders = canChangeReaders,
            Clock = new BsyncFixedClock(Now),
            Validator = validator,
            CanRead = canRead,
            ScopeFingerprint = scopeFingerprint,
            Readers = membership ? ReadersOf : null,
            PrincipalKey = membership ? static caller => caller.Principal.FindFirst(ClaimTypes.Name)?.Value : null,
            Rules = rules ? TestRules : null,
        });

    // Rules cases encode "text|projects|owner": rule "project" (authorized by the caller's project claims) and rule "mine"
    // (bound to the caller's name).
    private static readonly BsyncRules<BsyncConformanceDocument> TestRules = new BsyncRules<BsyncConformanceDocument>()
        .Add("project", static document => document.Title.Split('|') is [_, var projects, ..] ? projects.Split(',', StringSplitOptions.RemoveEmptyEntries) : [],
            static (caller, project) => caller.Principal.HasClaim("project", project))
        .AddForCaller("mine", static document => document.Title.Split('|') is [_, _, var owner] && owner.Length > 0 ? owner : null,
            static caller => caller.Principal.FindFirst(ClaimTypes.Name)?.Value);

    private static BsyncConformanceDocument Tombstone(string id, string title = "t") =>
        new() { Id = id, Title = title, Deleted = true, UpdatedAt = new BsyncHlcTimestamp(Now, 1, "n") };

    // A leaving pull to its end, one removal a page: the removals of every page.
    private static async Task<List<string>> PullLeaving(IBsyncTransport<BsyncConformanceDocument> client, BsyncCheckpoint since, BsyncSubscription subscription)
    {
        var removals = new List<string>();
        for (var pages = 0; pages < 100; pages++)
        {
            var page = await client.PullAsync(Subscribed(since, subscription) with { Leaving = true, BatchSize = 1 }).ConfigureAwait(false);
            BsyncCheck.True(!page.HasMore || page.Checkpoint != since);
            BsyncCheck.Equal(0, page.Changes.Count);
            removals.AddRange(page.Removals ?? []);
            since = page.Checkpoint;
            if (!page.HasMore)
            {
                return removals;
            }
        }

        throw new BsyncConformanceFailure("The leaving pull did not end after 100 pages.");
    }

    private static BsyncPullRequest Subscribed(BsyncCheckpoint since, BsyncSubscription subscription, params BsyncSubscription[] also) =>
        new(since, 10) { Features = [BsyncFeatures.Removals], Subscription = subscription, Also = also };

    // Membership cases encode the readers in the title: "text|alice,bob"; "text|!" makes the callback throw (A3), and
    // "<empty>" and "<null>" name a reader id that is empty or null.
    private static IEnumerable<string> ReadersOf(BsyncConformanceDocument document) =>
        document.Title.Split('|') is [_, var readers]
            ? readers == "!" ? throw new InvalidOperationException("readers bug") : readers.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(static reader => reader switch
            {
                "<empty>" => string.Empty,
                "<null>" => null!,
                _ => reader,
            })
            : [];

    /// <summary>A write handler of a delegate.</summary>
    private sealed class Handler(Func<BsyncWriteContext<BsyncConformanceDocument>, CancellationToken, Task<BsyncWriteDecision<BsyncConformanceDocument>>> handle) : IBsyncWriteHandler<BsyncConformanceDocument>
    {
        public async ValueTask<BsyncWriteDecision<BsyncConformanceDocument>> HandleAsync(BsyncWriteContext<BsyncConformanceDocument> write, CancellationToken cancellationToken) =>
            await handle(write, cancellationToken).ConfigureAwait(false);
    }

    private static BsyncCallContext User(string name, string scope = "default", string[]? projects = null) =>
        new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name), .. (projects ?? []).Select(p => new Claim("project", p))], "conformance")), scope);

    private static BsyncPullRequest WithRemovals(BsyncCheckpoint since, int limit) => new(since, limit) { Features = [BsyncFeatures.Removals] };

    private static BsyncCallContext Caller(string scope) =>
        new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "conformance")], "conformance")), scope);

    private static BsyncConformanceDocument Doc(string id, string title, long wall = Now) =>
        new() { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(wall, 0, "n") };

    private static BsyncPushOperation<BsyncConformanceDocument> Op(string opId, string docId, long? baseVersion, string title = "t", long wall = Now) =>
        new(opId, docId, baseVersion, Doc(docId, title, wall));

    private static async Task<IReadOnlyList<BsyncPushOutcome<BsyncConformanceDocument>>> Push(IBsyncTransport<BsyncConformanceDocument> client, params BsyncPushOperation<BsyncConformanceDocument>[] operations)
    {
        var outcomes = (await client.PushAsync(new BsyncPushRequest<BsyncConformanceDocument>(operations)).ConfigureAwait(false)).Outcomes;
        BsyncCheck.Equal(operations.Length, outcomes.Count);
        return outcomes;
    }

    private static async Task<List<BsyncRemoteChange<BsyncConformanceDocument>>> PullAll(IBsyncTransport<BsyncConformanceDocument> client, int batch = 2)
    {
        var all = new List<BsyncRemoteChange<BsyncConformanceDocument>>();
        var checkpoint = BsyncCheckpoint.Start;
        for (var pages = 0; pages < 1000; pages++)
        {
            var page = await client.PullAsync(new BsyncPullRequest(checkpoint, batch)).ConfigureAwait(false);
            BsyncCheck.True(page.Changes.Count <= batch);
            BsyncCheck.Equal(page.Changes.Count, page.Changes.Select(c => c.Document.Id).Distinct(StringComparer.Ordinal).Count());
            BsyncCheck.True(!page.HasMore || page.Checkpoint != checkpoint);
            all.AddRange(page.Changes);
            checkpoint = page.Checkpoint;
            if (!page.HasMore)
            {
                return all;
            }
        }

        throw new BsyncConformanceFailure("The feed did not end after 1000 pages.");
    }

    private static async Task<(List<BsyncRemoteChange<BsyncConformanceDocument>> Changes, BsyncCheckpoint Checkpoint)> PullAllFrom(IBsyncTransport<BsyncConformanceDocument> client, BsyncCheckpoint checkpoint)
    {
        var all = new List<BsyncRemoteChange<BsyncConformanceDocument>>();
        for (var pages = 0; pages < 1000; pages++)
        {
            var page = await client.PullAsync(new BsyncPullRequest(checkpoint, 50)).ConfigureAwait(false);
            all.AddRange(page.Changes);
            checkpoint = page.Checkpoint;
            if (!page.HasMore)
            {
                return (all, checkpoint);
            }
        }

        throw new BsyncConformanceFailure("The feed did not end after 1000 pages.");
    }

    private static T Single<T>(IReadOnlyList<T> items)
    {
        BsyncCheck.Equal(1, items.Count);
        return items[0];
    }

    private static async Task<TException> Catch<TException>(Func<Task> action)
        where TException : Exception
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (TException expected)
        {
            return expected;
        }
        catch (Exception other)
        {
            throw new BsyncConformanceFailure($"Expected {typeof(TException).Name}, got {other.GetType().Name}: {other.Message}");
        }

        throw new BsyncConformanceFailure($"Expected {typeof(TException).Name}, nothing was thrown.");
    }
}

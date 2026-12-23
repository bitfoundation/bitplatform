using Microsoft.EntityFrameworkCore;

namespace Bit.Bsync.Samples.Tasks.Server;

/// <summary>
/// Runs in the sync authority's transaction for every replicated write that would be accepted (ADR-014): enforces
/// <see cref="TaskRules"/>, recomputes <see cref="TaskDocument.Slug"/>, and saves the row through EF Core, so the
/// application's table and the replication feed commit together or not at all.
/// </summary>
public sealed class TaskWriteHandler : IBsyncWriteHandler<TaskDocument>
{
    /// <summary>Optional dependency, registered before serving writes. Also forward committed hints from the task authority.</summary>
    public TaskAudienceProjection? AudienceProjection { get; init; }

    public async ValueTask<BsyncWriteDecision<TaskDocument>> HandleAsync(BsyncWriteContext<TaskDocument> write, CancellationToken cancellationToken)
    {
        var task = write.Submitted;
        if (!task.Deleted && string.IsNullOrWhiteSpace(task.Title))
        {
            return BsyncWriteDecision<TaskDocument>.Reject(TaskRules.TitleRequired, "A task needs a title.");
        }

        task.Slug = TaskRules.Slug(task.Title);

        // The authority already owns the Tasks feed lock. Acquire every dependent feed before any domain/attachment read.
        if (AudienceProjection is not null)
            await AudienceProjection.AcquireLockAsync(write.Caller.Scope, write.Transaction!, cancellationToken);
        await using var db = TasksDb.Enlist(write.Connection!, write.Transaction!);
        var tenant = write.Caller.Scope;

        // Attachments (task F1): the bytes must be on the server, verified, uploaded by this tenant. A client uploads them
        // before it sends the task; if one is missing anyway (another device's upload still running), try again later.
        var hashes = task.Deleted ? [] : task.Attachments.Select(a => a.Sha256).Distinct(StringComparer.Ordinal).ToList();
        var held = await db.TenantBlobs.Where(b => b.Tenant == tenant && hashes.Contains(b.Sha256)).ToDictionaryAsync(b => b.Sha256, b => b.Size, cancellationToken);
        if (task.Attachments.Any(a => !held.TryGetValue(a.Sha256, out var size) || size != a.Size) && !task.Deleted)
        {
            return BsyncWriteDecision<TaskDocument>.RetryLater(BsyncPushErrorCodes.DependencyMissing, "An attachment has not been uploaded yet.");
        }
        var row = await db.Tasks.SingleOrDefaultAsync(t => t.Tenant == tenant && t.Id == task.Id, cancellationToken);
        if (row is null)
        {
            row = new TaskEntity { Tenant = tenant, Id = task.Id };
            db.Tasks.Add(row);
        }

        row.Title = task.Title;
        row.Slug = task.Slug;
        row.Done = task.Done;
        row.Deleted = task.Deleted;
        task.Revision = ++row.Revision;
        row.ChangedBy = write.Caller.Principal.FindFirst("sub")?.Value;
        db.TaskAttachments.RemoveRange(await db.TaskAttachments.Where(a => a.Tenant == tenant && a.TaskId == task.Id).ToListAsync(cancellationToken));
        if (!task.Deleted)
        {
            db.TaskAttachments.AddRange(task.Attachments.DistinctBy(a => a.Id, StringComparer.Ordinal).Select(a => new TaskAttachment
            {
                Tenant = tenant,
                TaskId = task.Id,
                AttachmentId = a.Id,
                Sha256 = a.Sha256,
                Size = a.Size,
                ContentType = a.ContentType,
                FileName = a.FileName,
            }));
        }

        await db.SaveChangesAsync(cancellationToken);
        if (AudienceProjection is not null)
            await AudienceProjection.PublishAsync(write.Connection!, write.Transaction!, tenant, task.Id, cancellationToken);

        return BsyncWriteDecision<TaskDocument>.Accept(task);
    }
}

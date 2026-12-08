using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Port plan O4 and O5: how an EF Core entity set maps Guid keys and the members an application maintains itself, checked
/// on an EF model built without a database.
/// </summary>
[TestClass]
public sealed class EntitySetMappingTests
{
    [TestMethod(DisplayName = "O4: Guid keys are written in the collection's GuidFormat, N by default")]
    public void GuidKeysFollowTheFormat()
    {
        var id = Guid.Parse("0196a3f2-7c4e-7d10-9a1b-0123456789ab");
        var row = new Row { Id = id, Title = "t" };

        Assert.AreEqual(id.ToString("N"), Set().Map(Model()).IdOf(row));
        Assert.AreEqual(id.ToString("D"), Set("D").Map(Model()).IdOf(row));
    }

    [TestMethod(DisplayName = "O4: a replica id is a key only in the canonical form, so one row never has two document ids")]
    public void OnlyCanonicalIdsAreKeys()
    {
        var id = Guid.CreateVersion7();
        var dashed = Set("D").Map(Model());
        var compact = Set().Map(Model());

        Assert.IsTrue(dashed.TryKeyOf(id.ToString("D"), out var key));
        Assert.AreEqual(id, key);
        Assert.IsFalse(dashed.TryKeyOf(id.ToString("N"), out _));
        Assert.IsTrue(compact.TryKeyOf(id.ToString("N"), out _));
        Assert.IsFalse(compact.TryKeyOf(id.ToString("D"), out _));
        Assert.IsFalse(compact.TryKeyOf("not-a-guid", out _));
    }

    [TestMethod(DisplayName = "O4: GuidFormat accepts only N and D")]
    public void GuidFormatIsValidated() =>
        Assert.ThrowsExactly<ArgumentException>(() => new BsyncEntitySet<Doc, Row> { ScopeOf = _ => "s", GuidFormat = "B" });

    [TestMethod(DisplayName = "O4: BsyncIds.NewGuid creates time-ordered version 7 ids in the requested form")]
    public void NewGuidIsTimeOrdered()
    {
        var compact = BsyncIds.NewGuid();
        var dashed = BsyncIds.NewGuid("D");

        Assert.AreEqual(32, compact.Length);
        Assert.AreEqual(7, Guid.ParseExact(compact, "N").Version);
        Assert.AreEqual(36, dashed.Length);
        Assert.AreEqual(7, Guid.ParseExact(dashed, "D").Version);
        Assert.IsTrue(BsyncIds.IsValid(compact));
        Assert.ThrowsExactly<ArgumentException>(() => BsyncIds.NewGuid("X"));
    }

    [TestMethod(DisplayName = "O5: ignored members, concurrency tokens and the entity's own UpdatedAt are never written from a document")]
    public void ApplicationMaintainedMembersAreNotWritten()
    {
        var set = new BsyncEntitySet<Doc, Row> { ScopeOf = r => r.TenantId, IgnoredMembers = new HashSet<string> { nameof(Row.TenantId), nameof(Row.CreatedAt) } };
        var mapping = set.Map(Model());
        var stamped = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var row = new Row { Id = Guid.CreateVersion7(), Title = "old", TenantId = "tenant-a", CreatedAt = stamped, Version = 7, UpdatedAt = stamped };

        mapping.Apply(new Doc { Title = "new", TenantId = "tenant-b", CreatedAt = DateTimeOffset.MaxValue, Version = 99 }, row);

        Assert.AreEqual("new", row.Title);
        Assert.AreEqual("tenant-a", row.TenantId);
        Assert.AreEqual(stamped, row.CreatedAt);
        Assert.AreEqual(7, row.Version);
        Assert.AreEqual(stamped, row.UpdatedAt);
    }

    [TestMethod(DisplayName = "O5: ignored members are not published, concurrency tokens are (read-only)")]
    public void ReadsLeaveIgnoredMembersOut()
    {
        var set = new BsyncEntitySet<Doc, Row> { ScopeOf = r => r.TenantId, IgnoredMembers = new HashSet<string> { nameof(Row.TenantId) } };
        var document = set.Map(Model()).ToDocument(new Row { Id = Guid.CreateVersion7(), Title = "t", TenantId = "tenant-a", Version = 3 });

        Assert.AreEqual("t", document.Title);
        Assert.IsNull(document.TenantId);
        Assert.AreEqual(3, document.Version);
    }

    private static BsyncEntitySet<Doc, Row> Set(string format = "N") => new() { ScopeOf = r => r.TenantId, GuidFormat = format };

    private static IModel Model()
    {
        var builder = new ModelBuilder();
        // A model builder without a provider discovers no properties by convention, so the test model declares them.
        builder.Entity<Row>(row =>
        {
            row.HasKey(r => r.Id);
            row.Property(r => r.Title);
            row.Property(r => r.TenantId);
            row.Property(r => r.CreatedAt);
            row.Property(r => r.UpdatedAt);
            row.Property(r => r.Version).IsConcurrencyToken();
        });
        return (IModel)builder.FinalizeModel();
    }

    public sealed class Doc : IBsyncEntity
    {
        public string Id { get; set; } = string.Empty;

        public BsyncHlcTimestamp UpdatedAt { get; set; }

        public bool Deleted { get; set; }

        public string Title { get; set; } = string.Empty;

        public string? TenantId { get; set; }

        public DateTimeOffset CreatedAt { get; set; }

        public long Version { get; set; }
    }

    public sealed class Row
    {
        [Key]
        public Guid Id { get; set; }

        public string Title { get; set; } = string.Empty;

        public string TenantId { get; set; } = string.Empty;

        public DateTimeOffset CreatedAt { get; set; }

        public DateTimeOffset UpdatedAt { get; set; }

        public long Version { get; set; }
    }
}

using Microsoft.EntityFrameworkCore;

namespace Bit.Bsync.Demo.Server.Data;

/// <summary>
/// The demo server's own DbContext, as an application would have one: Bsync keeps the live page's feed - documents,
/// receipts, read membership - in tables of its model, added by <see cref="BitBsyncServerEntityFrameworkCore.AddBitBsync"/>.
/// An application adds them next to its own entities and creates them with its migrations; this demo has no other
/// tables, so it creates them with <c>EnsureCreated</c> at startup (see Program.cs).
/// </summary>
public sealed class BsyncDemoDbContext(DbContextOptions<BsyncDemoDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddBitBsync();
}

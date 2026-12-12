using Microsoft.EntityFrameworkCore;

namespace Bit.Bsync.SizeProbes;

/// <summary>The app's own EF Core context in the Bsqlite probes, on its Bit.Bsqlite database.</summary>
public sealed class ProbeDbContext(DbContextOptions<ProbeDbContext> options) : DbContext(options)
{
    public DbSet<ProbeItem> Items => Set<ProbeItem>();
}

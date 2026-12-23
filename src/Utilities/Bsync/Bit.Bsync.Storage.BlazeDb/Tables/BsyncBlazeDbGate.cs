using System.Runtime.CompilerServices;
using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// The one turn Bsync's stores take on a BlazeDb database. BlazeDb's reads take no lock and must not overlap a write on
/// another thread, so the replica stores and the orchestration store of one database all go through the same gate.
/// </summary>
internal static class BsyncBlazeDbGate
{
    private static readonly ConditionalWeakTable<BlazeDbDatabase, SemaphoreSlim> Gates = [];

    public static SemaphoreSlim Of(BlazeDbDatabase database) => Gates.GetValue(database, static _ => new SemaphoreSlim(1, 1));
}

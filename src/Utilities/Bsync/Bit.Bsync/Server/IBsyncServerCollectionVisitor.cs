
namespace Bit.Bsync;

/// <summary>Receives each registered collection with its authority, for example to map its endpoints.</summary>
public interface IBsyncServerCollectionVisitor
{
    /// <summary>Called once per collection, in registration order.</summary>
    void Visit<TDocument>(BsyncServerCollection<TDocument> collection, IBsyncAuthority<TDocument> authority)
        where TDocument : class, IBsyncEntity;
}

namespace Bit.Bsync;

/// <summary>Another process/tab still uses account resources; no deletion was performed by this attempt.</summary>
public sealed class BsyncAccountResourcesInUseException() : Exception("Account resources are in use; close other account lifetimes and retry.");

namespace Bit.Bsync;

/// <summary>Receiver policy for an already durably claimed outbox row; it does not own a database transaction.</summary>
public static class BsyncExternalEffectDelivery
{
    /// <summary>Resolves prior ambiguity according to declared receiver capabilities before sending.</summary>
    public static async Task<BsyncExternalEffectOutcome> DispatchAsync(IBsyncExternalEffectReceiver receiver, BsyncExternalEffect effect,
        bool previouslyAttempted, CancellationToken cancellationToken)
    {
        if (!await receiver.AuthorizeAsync(effect, cancellationToken)) return BsyncExternalEffectOutcome.CredentialsUnavailable;
        if (previouslyAttempted && receiver.Capabilities.StatusLookup)
        {
            var status = await receiver.LookupAsync(effect, cancellationToken);
            switch (status)
            {
                case BsyncExternalEffectStatus.Succeeded: return BsyncExternalEffectOutcome.Succeeded;
                case BsyncExternalEffectStatus.Rejected: return BsyncExternalEffectOutcome.Rejected;
                case BsyncExternalEffectStatus.Pending: return BsyncExternalEffectOutcome.RetryLater;
                case BsyncExternalEffectStatus.NotExecuted: previouslyAttempted = false; break;
                case BsyncExternalEffectStatus.Unknown: break;
                default: throw new InvalidDataException("Unknown external status.");
            }
        }
        if (previouslyAttempted && !receiver.Capabilities.Deduplicates) return BsyncExternalEffectOutcome.ReconciliationRequired;
        try { return await receiver.SendAsync(effect, cancellationToken); }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // A send exception says nothing about whether the receiver committed. Only declared reconciliation
            // mechanisms justify another automatic attempt. The durable attempt marker predates this call.
            return receiver.Capabilities.Deduplicates || receiver.Capabilities.StatusLookup
                ? BsyncExternalEffectOutcome.RetryLater : BsyncExternalEffectOutcome.ReconciliationRequired;
        }
    }
}

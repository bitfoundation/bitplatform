using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>Encodes <see cref="BsyncPushOutcomeKind"/> as its wire name; integers and unknown names are rejected.</summary>
public sealed class BsyncPushOutcomeKindJsonConverter : JsonStringEnumConverter<BsyncPushOutcomeKind>
{
    /// <summary>Creates the converter.</summary>
    public BsyncPushOutcomeKindJsonConverter()
        : base(namingPolicy: null, allowIntegerValues: false)
    {
    }
}

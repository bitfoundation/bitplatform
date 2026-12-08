
namespace Bit.Bsync;

/// <summary>Direction of durable blob work.</summary>
public enum BsyncBlobTransferDirection
{
    /// <summary>Device to authority.</summary>
    Upload,
    /// <summary>Authority to device.</summary>
    Download,
}

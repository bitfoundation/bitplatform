using System.Security.Cryptography;
using System.Text;

namespace Bit.Bsync;

internal static class BsyncMaintenanceOwnerSupport
{
    internal static bool Hash(string value) => value.Length == 64 && value.All(char.IsAsciiHexDigitLower);
    internal static string Digest(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    internal static void Validate(BsyncMaintenancePageRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.MaximumItems, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.MaximumBytes, 1);
    }
}

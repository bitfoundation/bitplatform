using System.Runtime.CompilerServices;

// These blob wire contracts moved to Bit.Bsync (core) so Bit.Bsync.Server.AspNetCore serves blob and multipart routes
// without this package. The forwards keep assemblies compiled against an earlier Bit.Bsync.Attachments working.
[assembly: TypeForwardedTo(typeof(Bit.Bsync.BsyncBlobCodes))]
[assembly: TypeForwardedTo(typeof(Bit.Bsync.IBsyncMultipartUploadProtocol))]
[assembly: TypeForwardedTo(typeof(Bit.Bsync.BsyncMultipartUploadSession))]
[assembly: TypeForwardedTo(typeof(Bit.Bsync.BsyncMultipartPartTicket))]
[assembly: TypeForwardedTo(typeof(Bit.Bsync.BsyncMultipartPartReceipt))]

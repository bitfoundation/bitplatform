using System.Text.Json.Serialization;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[JsonSerializable(typeof(Card))]
public sealed partial class CardJsonContext : JsonSerializerContext;

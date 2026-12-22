using System.Text.Json.Serialization;

namespace Bit.Bsync.Tests.TestSupport;

/// <summary>
/// The same <see cref="Note"/> metadata as <see cref="NoteJsonContext"/>, written indented: a server whose serializer output
/// changed between two attempts of an operation (protocol §4 fingerprints).
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Note))]
public sealed partial class IndentedNoteJsonContext : JsonSerializerContext;

namespace Bit.Bsync;

/// <summary>
/// Source-generated JSON for the store's own metadata fields (rejection arguments, group members) and, in multi-tab mode,
/// the rows and messages tabs exchange.
/// </summary>
[System.Text.Json.Serialization.JsonSerializable(typeof(string[]))]
[System.Text.Json.Serialization.JsonSerializable(typeof(Dictionary<string, string>))]
[System.Text.Json.Serialization.JsonSerializable(typeof(BsyncBlazeDbRecordRow))]
[System.Text.Json.Serialization.JsonSerializable(typeof(BsyncBlazeDbIndexRow))]
[System.Text.Json.Serialization.JsonSerializable(typeof(BsyncBlazeDbMetaRow))]
[System.Text.Json.Serialization.JsonSerializable(typeof(BsyncBlazeDbTabMessage))]
internal sealed partial class BsyncBlazeDbJson : System.Text.Json.Serialization.JsonSerializerContext;

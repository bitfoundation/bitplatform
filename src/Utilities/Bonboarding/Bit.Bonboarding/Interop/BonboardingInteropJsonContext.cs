using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.Bonboarding;

/// <summary>
/// What the browser reports that JS interop can't read by reflection in a Native AOT app: the structs and the enum
/// these records carry.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BonboardingBrowserEnvironment))]
[JsonSerializable(typeof(BonboardingStepGeometry))]
internal sealed partial class BonboardingInteropJsonContext : JsonSerializerContext;

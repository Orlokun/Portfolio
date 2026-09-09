using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orlo.Content;

/// <summary>
/// Source-generated serialization metadata. Blazor WebAssembly trims unused IL on publish,
/// which breaks reflection-based deserialization; going through this context keeps the
/// content models intact and avoids the reflection fallback entirely.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(SiteConfig))]
[JsonSerializable(typeof(ContentIndex))]
[JsonSerializable(typeof(PostMeta))]
[JsonSerializable(typeof(PostBody))]
public sealed partial class ContentJsonContext : JsonSerializerContext
{
}

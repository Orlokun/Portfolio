namespace Orlo.ContentGen;

/// <summary>
/// Helpers for walking the loosely-typed graph YamlDotNet produces
/// (<see cref="Dictionary{TKey,TValue}"/> of object to object, and <see cref="List{T}"/> of object).
/// The Hugo config and front matter are hand-maintained and irregular — several keys are
/// present but empty, and a few are mis-indented — so every accessor tolerates a miss.
/// </summary>
internal static class Yaml
{
    public static object? Get(object? node, params string[] path)
    {
        foreach (var key in path)
        {
            if (node is not IDictionary<object, object> map) return null;
            if (!map.TryGetValue(key, out var next)) return null;
            node = next;
        }
        return node;
    }

    public static string Str(object? node, params string[] path)
        => Get(node, path) as string ?? "";

    public static bool Bool(object? node, params string[] path)
        => Get(node, path) is string s && bool.TryParse(s, out var b) && b;

    public static List<object> List(object? node, params string[] path)
        => Get(node, path) as List<object> ?? [];

    public static List<string> Strings(object? node, params string[] path)
        => List(node, path).OfType<string>().ToList();

    /// <summary>
    /// Parses the date formats the content uses. Front matter carries RFC 3339 stamps, but
    /// YamlDotNet hands back an untyped string here because the front matter is read with the
    /// plain deserializer, so parse explicitly rather than relying on the schema.
    /// </summary>
    public static DateTimeOffset Date(object? value)
    {
        switch (value)
        {
            case DateTime dt:
                return new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc));
            case DateTimeOffset dto:
                return dto;
            case string s when DateTimeOffset.TryParse(
                s, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var parsed):
                return parsed;
            default:
                return default;
        }
    }
}

using System.Net;
using System.Net.Http.Json;
using Orlo.Content;

namespace Orlo.Web.Services;

/// <summary>
/// Reads the site's generated content. Everything is static JSON produced at build time by
/// <c>Orlo.ContentGen</c>, so the app needs no backend — the whole site can be served from a
/// static host.
/// </summary>
/// <remarks>
/// The config and the post index are fetched once and reused for the session: they are small,
/// they never change between deployments, and caching them keeps navigation between sections
/// from re-fetching. Post bodies are fetched on demand and cached by slug.
/// </remarks>
public sealed class SiteContent(HttpClient http)
{
    /// <summary>
    /// Cache-busting token for the generated JSON, stamped once per deployment.
    /// </summary>
    /// <remarks>
    /// GitHub Pages serves static files with a ten-minute cache lifetime, during which a browser
    /// will not even ask the server for a fresh copy. The generated content lives at fixed paths,
    /// so a publish that changes only <c>hugo.yaml</c> or a post would otherwise reach returning
    /// visitors late. Appending the app's version makes each deployment a distinct URL, which the
    /// browser has no cached entry for. Caching is not disabled, only scoped to a deployment: the
    /// URL is stable until the next publish, so repeat visits in between are still served locally.
    /// The version comes from <c>-p:Version=</c> in the deploy workflow, and is 1.0.0.0 locally.
    /// </remarks>
    private static readonly string Version =
        typeof(SiteContent).Assembly.GetName().Version?.ToString() ?? "dev";

    private static string Bust(string path) => $"{path}?v={Version}";

    private readonly Dictionary<string, PostBody?> _bodies = new(StringComparer.OrdinalIgnoreCase);
    private Task<SiteConfig>? _config;
    private Task<ContentIndex>? _index;

    public Task<SiteConfig> GetConfigAsync() =>
        _config ??= LoadAsync("content/site.json", ContentJsonContext.Default.SiteConfig, new SiteConfig());

    public Task<ContentIndex> GetIndexAsync() =>
        _index ??= LoadAsync("content/index.json", ContentJsonContext.Default.ContentIndex, new ContentIndex());

    /// <summary>Returns the rendered body for a post, or null when there is no such post.</summary>
    public async Task<PostBody?> GetPostAsync(string section, string slug)
    {
        var key = $"{section}/{slug}";
        if (_bodies.TryGetValue(key, out var cached)) return cached;

        PostBody? body;
        try
        {
            body = await http.GetFromJsonAsync(Bust($"content/posts/{key}.json"), ContentJsonContext.Default.PostBody);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // An unknown slug is a 404 for the visitor, not an error for the app.
            body = null;
        }

        _bodies[key] = body;
        return body;
    }

    /// <summary>Posts in a section, newest first.</summary>
    public async Task<IReadOnlyList<PostMeta>> GetSectionAsync(string section) =>
        (await GetIndexAsync()).BySection(section).ToList();

    public async Task<PostMeta?> GetMetaAsync(string section, string slug)
    {
        var index = await GetIndexAsync();
        return index.Posts.FirstOrDefault(p =>
            string.Equals(p.Section, section, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(p.Slug, slug, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<T> LoadAsync<T>(
        string url,
        System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo,
        T fallback)
    {
        try
        {
            return await http.GetFromJsonAsync(Bust(url), typeInfo) ?? fallback;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException)
        {
            // Missing or malformed generated content should degrade to an empty site rather
            // than a blank page with an exception in the console.
            Console.Error.WriteLine($"content: could not load {url}: {ex.Message}");
            return fallback;
        }
    }
}

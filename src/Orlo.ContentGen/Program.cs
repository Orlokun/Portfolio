using System.Text.Json;
using Markdig;
using Orlo.Content;
using Orlo.ContentGen;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

// Generates the Blazor site's content from the existing Hugo sources, so posts stay authored
// as markdown in OrloSite/content and the site config stays in OrloSite/hugo.yaml.
//
//   Usage: Orlo.ContentGen <hugo-site-dir> <output-dir> [<prerender-dir> <index.html>]
//
// Given the last two, it also writes a crawlable HTML file per route. See Prerender.

if (args.Length is not (2 or 4))
{
    Console.Error.WriteLine("usage: Orlo.ContentGen <hugo-site-dir> <output-dir> [<prerender-dir> <index.html>]");
    return 1;
}

var siteDir = Path.GetFullPath(args[0]);
var outDir = Path.GetFullPath(args[1]);
var prerenderDir = args.Length is 4 ? Path.GetFullPath(args[2]) : null;
var templatePath = args.Length is 4 ? Path.GetFullPath(args[3]) : null;
var contentDir = Path.Combine(siteDir, "content");
var configPath = Path.Combine(siteDir, "hugo.yaml");

if (!Directory.Exists(contentDir))
{
    Console.Error.WriteLine($"error: no content directory at {contentDir}");
    return 1;
}

// 'unsafe: true' in hugo.yaml lets posts embed raw HTML for layout, and several of them do.
// Markdig passes HTML through by default, which matches that behaviour.
var markdown = new MarkdownPipelineBuilder()
    .UseAdvancedExtensions()
    .UseAutoIdentifiers()
    .UseAutoLinks()
    .Build();

var yaml = new DeserializerBuilder()
    .IgnoreUnmatchedProperties()
    .WithNamingConvention(NullNamingConvention.Instance)
    .Build();

Directory.CreateDirectory(outDir);

// --- Site configuration -----------------------------------------------------------------
SiteConfig? siteConfig = null;
if (File.Exists(configPath))
{
    var root = yaml.Deserialize<object>(File.ReadAllText(configPath));
    var config = siteConfig = new ConfigConverter(markdown).Convert(root);
    WriteJson(Path.Combine(outDir, "site.json"), config, ContentJsonContext.Default.SiteConfig);
    Console.WriteLine($"content: site.json ({config.Menu.Count} menu items, " +
                      $"{config.Experience.Items.Count} roles, {config.Education.Items.Count} degrees, " +
                      $"{config.Research.Items.Count} publications)");
}
else
{
    Console.Error.WriteLine($"warning: no hugo.yaml at {configPath}; site config not generated");
}

// --- Posts ------------------------------------------------------------------------------
var converter = new PostConverter(markdown, yaml);
var index = new ContentIndex();
var postsDir = Path.Combine(outDir, "posts");

// Regenerate from scratch: a post deleted from the Hugo source must not linger in the output.
if (Directory.Exists(postsDir)) Directory.Delete(postsDir, recursive: true);

var bodies = new Dictionary<string, PostBody>(StringComparer.OrdinalIgnoreCase);
var drafts = 0;
foreach (var sectionDir in Directory.EnumerateDirectories(contentDir).OrderBy(d => d))
{
    var section = Path.GetFileName(sectionDir);
    if (section.StartsWith('.')) continue;

    foreach (var file in Directory.EnumerateFiles(sectionDir, "*.md").OrderBy(f => f))
    {
        var post = converter.Convert(file, section);
        if (post is null)
        {
            drafts++;
            continue;
        }

        index.Posts.Add(post.Meta);
        bodies[$"{post.Meta.Section}/{post.Meta.Slug}"] = post.Body;
        var bodyPath = Path.Combine(postsDir, section, $"{post.Meta.Slug}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(bodyPath)!);
        WriteJson(bodyPath, post.Body, ContentJsonContext.Default.PostBody);
    }
}

index.Posts = index.Posts.OrderByDescending(p => p.Date).ToList();
WriteJson(Path.Combine(outDir, "index.json"), index, ContentJsonContext.Default.ContentIndex);

var sections = index.Posts.Select(p => p.Section).Distinct().OrderBy(s => s);
Console.WriteLine($"content: {index.Posts.Count} posts across {string.Join(", ", sections)}" +
                  (drafts > 0 ? $" ({drafts} drafts skipped)" : ""));

// --- Prerendered HTML -------------------------------------------------------------------
if (prerenderDir is not null && templatePath is not null)
{
    if (siteConfig is null)
    {
        Console.Error.WriteLine("warning: no site config; prerendered HTML not generated");
    }
    else if (!File.Exists(templatePath))
    {
        Console.Error.WriteLine($"error: no index.html template at {templatePath}");
        return 1;
    }
    else
    {
        // Regenerate from scratch, so a route that no longer exists stops being served.
        if (Directory.Exists(prerenderDir)) Directory.Delete(prerenderDir, recursive: true);
        Directory.CreateDirectory(prerenderDir);

        var prerender = new Prerender(File.ReadAllText(templatePath), siteConfig);
        var routes = prerender.WriteAll(prerenderDir, index,
            meta => bodies.GetValueOrDefault($"{meta.Section}/{meta.Slug}"));

        Console.WriteLine($"content: prerendered {routes.Count} routes, sitemap.xml and robots.txt");
    }
}

return 0;

static void WriteJson<T>(string path, T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo)
    => File.WriteAllText(path, JsonSerializer.Serialize(value, typeInfo));

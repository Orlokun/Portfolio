using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Orlo.Content;
using YamlDotNet.Serialization;

namespace Orlo.ContentGen;

internal sealed record ConvertedPost(PostMeta Meta, PostBody Body);

/// <summary>Turns a single Hugo content file into its metadata and its rendered body.</summary>
internal sealed class PostConverter(MarkdownPipeline markdown, IDeserializer yaml)
{
    private const int WordsPerMinute = 200;

    /// <summary>Returns null when the file is a draft, and so is not published.</summary>
    public ConvertedPost? Convert(string path, string section)
    {
        var raw = File.ReadAllText(path);
        var (frontMatter, body) = Split(raw);
        var fm = frontMatter.Length > 0 ? yaml.Deserialize<object>(frontMatter) : null;

        if (Yaml.Bool(fm, "draft")) return null;

        // Hugo lowercases the filename to form the URL; keep the same slugs so existing
        // links and search results survive the move.
        var slug = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();

        var document = Markdown.Parse(body, markdown);
        var html = AssetPath.NormalizeHtml(Render(document));

        var meta = new PostMeta
        {
            Slug = slug,
            Section = section,
            Title = Yaml.Str(fm, "title"),
            Date = Yaml.Date(Yaml.Get(fm, "date")),
            Author = Yaml.Str(fm, "author"),
            Description = Yaml.Str(fm, "description"),
            Image = AssetPath.Normalize(Yaml.Str(fm, "image")),
            GithubLink = Yaml.Str(fm, "github_link"),
            Tags = Yaml.Strings(fm, "tags"),
            Badges = Yaml.Strings(fm, "badges"),
            // 'featured' is written as an empty key with 'name'/'link' as siblings in the
            // source files, so read them from the top level rather than under 'featured'.
            FeaturedName = Yaml.Str(fm, "name"),
            FeaturedLink = Yaml.Str(fm, "link"),
            GameId = Yaml.Str(fm, "game"),
            Toc = Yaml.Bool(fm, "toc"),
            ReadTimeMinutes = Math.Max(1, CountWords(body) / WordsPerMinute),
        };

        return new ConvertedPost(meta, new PostBody
        {
            Slug = slug,
            Section = section,
            Html = html,
            Toc = BuildToc(document),
        });
    }

    /// <summary>Splits leading <c>---</c>-delimited YAML front matter from the markdown body.</summary>
    private static (string FrontMatter, string Body) Split(string raw)
    {
        var text = raw.TrimStart('﻿', ' ', '\r', '\n');
        if (!text.StartsWith("---", StringComparison.Ordinal)) return ("", raw);

        var firstLineEnd = text.IndexOf('\n');
        if (firstLineEnd < 0) return ("", raw);

        var closing = text.IndexOf("\n---", firstLineEnd, StringComparison.Ordinal);
        if (closing < 0) return ("", raw);

        var frontMatter = text[(firstLineEnd + 1)..closing];
        var afterClosing = text.IndexOf('\n', closing + 1);
        var body = afterClosing < 0 ? "" : text[(afterClosing + 1)..];
        return (frontMatter, body);
    }

    private string Render(MarkdownDocument document)
    {
        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        markdown.Setup(renderer);
        renderer.Render(document);
        writer.Flush();
        return writer.ToString();
    }

    private static List<TocEntry> BuildToc(MarkdownDocument document) =>
        document.Descendants<HeadingBlock>()
            .Where(h => h.Level is >= 2 and <= 4)
            .Select(h => new TocEntry
            {
                Id = h.GetAttributes().Id ?? "",
                Text = HeadingText(h),
                Level = h.Level,
            })
            .Where(e => e.Id.Length > 0 && e.Text.Length > 0)
            .ToList();

    private static string HeadingText(HeadingBlock heading) =>
        heading.Inline is null
            ? ""
            : string.Concat(heading.Inline.Descendants<LiteralInline>().Select(l => l.Content.ToString())).Trim();

    /// <summary>
    /// Counts words for the read-time estimate. The posts embed raw HTML for layout, so strip
    /// tags first — otherwise attribute noise inflates the count.
    /// </summary>
    private static int CountWords(string body)
    {
        var withoutTags = System.Text.RegularExpressions.Regex.Replace(body, "<[^>]*>", " ");
        return withoutTags.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
    }
}

using System.Text.Json.Serialization;

namespace Orlo.Content;

/// <summary>
/// A post's front matter plus everything the list pages need, without the body.
/// The body lives in a separate file so listing a section stays one small fetch.
/// </summary>
public sealed class PostMeta
{
    /// <summary>URL segment, derived from the source filename (e.g. <c>wrongdev_010</c>).</summary>
    public string Slug { get; set; } = "";

    /// <summary>Section the post belongs to: <c>blogs</c>, <c>games</c>, <c>reviews</c>, <c>writing</c>.</summary>
    public string Section { get; set; } = "";

    public string Title { get; set; } = "";
    public DateTimeOffset Date { get; set; }
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string Image { get; set; } = "";
    public string GithubLink { get; set; } = "";
    public List<string> Tags { get; set; } = [];
    public List<string> Badges { get; set; } = [];

    /// <summary>Optional "Demo"-style link carried in the front matter.</summary>
    public string FeaturedName { get; set; } = "";
    public string FeaturedLink { get; set; } = "";

    /// <summary>Whether to render a table of contents on the single page.</summary>
    public bool Toc { get; set; }

    /// <summary>Estimated read time in minutes, computed from the rendered body.</summary>
    public int ReadTimeMinutes { get; set; }

    /// <summary>
    /// Id of a playable game to mount on this post's page, when one is registered
    /// in <c>Orlo.Games</c>. Set via the <c>game</c> front matter key.
    /// </summary>
    public string GameId { get; set; } = "";

    [JsonIgnore]
    public string Url => $"/{Section}/{Slug}";
}

/// <summary>A post's rendered body, fetched only when the single page is opened.</summary>
public sealed class PostBody
{
    public string Slug { get; set; } = "";
    public string Section { get; set; } = "";
    /// <summary>Markdown rendered to HTML at build time.</summary>
    public string Html { get; set; } = "";
    public List<TocEntry> Toc { get; set; } = [];
}

public sealed class TocEntry
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
    public int Level { get; set; }
}

/// <summary>The full set of published posts, grouped by section.</summary>
public sealed class ContentIndex
{
    public List<PostMeta> Posts { get; set; } = [];

    public IEnumerable<PostMeta> BySection(string section) =>
        Posts.Where(p => string.Equals(p.Section, section, StringComparison.OrdinalIgnoreCase))
             .OrderByDescending(p => p.Date);
}

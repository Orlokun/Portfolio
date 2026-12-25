using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Orlo.Content;

namespace Orlo.ContentGen;

/// <summary>
/// Writes a crawlable HTML file for every route the Blazor app serves.
///
/// <remarks>
/// A Blazor WebAssembly app renders in the browser, so the HTML a static host returns carries no
/// content at all — a crawler that does not run JavaScript sees only the boot placeholder, and
/// every route returns the same <c>404.html</c> fallback, which means the same title and the same
/// description for the whole site. Search engines that do render JavaScript still read one page;
/// crawlers that do not, among them most of the ones that feed language models, read nothing.
///
/// So the generator writes the content twice: once as the JSON the running app fetches, and once
/// as plain HTML for whoever asks the server directly. The HTML is the same content the app
/// renders, visible to any reader — it is a prerender, not a separate page served to crawlers.
/// Blazor boots over it and takes the page from there.
/// </remarks>
/// </summary>
public sealed class Prerender
{
    private const string BodyOpen = "<!--prerender-->";
    private const string BodyClose = "<!--/prerender-->";
    private const string HeadMark = "<!--head-->";

    private readonly string _template;
    private readonly SiteConfig _config;
    private readonly string _baseUrl;
    private readonly string _person;

    public Prerender(string template, SiteConfig config)
    {
        if (!template.Contains(BodyOpen) || !template.Contains(BodyClose) || !template.Contains(HeadMark))
            throw new InvalidOperationException(
                $"index.html is missing the {BodyOpen}/{BodyClose} or {HeadMark} markers the prerenderer writes into.");

        _template = template;
        _config = config;
        _baseUrl = config.BaseUrl.TrimEnd('/');

        // "Orlando Guerrero: Creative Portfolio" -> "Orlando Guerrero". The site title is the one
        // place the full name already lives, so the structured data follows it rather than
        // repeating it here.
        _person = (config.Title.Split(':')[0]).Trim();
    }

    /// <summary>Writes every page, the sitemap and robots.txt. Returns the routes written.</summary>
    public IReadOnlyList<string> WriteAll(string outDir, ContentIndex index, Func<PostMeta, PostBody?> body)
    {
        // Ten of the blog posts carry the same front-matter title, so without this they would
        // produce ten identical <title> tags — a search result cannot tell them apart, and nor
        // can a reader scanning one. Their dates do distinguish them, so serial posts are
        // labelled by date. Distinct titles in the source would be better; this only keeps the
        // duplicates from collapsing into one.
        var serial = index.Posts
            .GroupBy(Heading, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var pages = new List<Page> { Home() };
        pages.AddRange(Sections(index));
        pages.AddRange(index.Posts.Select(p => Post(p, body(p), serial)));
        pages.Add(Play());

        foreach (var page in pages) Write(outDir, page);

        WriteSitemap(outDir, pages);
        WriteRobots(outDir);
        return pages.Select(p => p.Route).ToList();
    }

    // --- pages ---------------------------------------------------------------------------

    private Page Home()
    {
        var b = new StringBuilder();
        var hero = _config.Hero;

        if (hero.Enable)
            b.Append("<section class=\"hero\"><div class=\"hero__text\">")
             .Append($"<p class=\"hero__intro\">{E(hero.Intro)}</p>")
             // The visible page shows "Orlando."; a crawler reading one heading to learn whose
             // site this is gets more from the full name, and it is the same person either way.
             .Append($"<h1 class=\"hero__title\">{E(_person)}</h1>")
             .Append($"<p class=\"hero__subtitle\">{E(hero.Subtitle)}</p>")
             .Append($"<p class=\"hero__content\">{E(hero.Content)}</p>")
             .Append("</div>")
             .Append(hero.Image is "" ? ""
                 : $"<div class=\"hero__image\"><img src=\"{E(hero.Image.TrimStart('/'))}\" alt=\"{E(_person)}\" /></div>")
             .Append("</section>");

        if (_config.About.Enable)
            b.Append($"<section class=\"section\" id=\"about\"><h2 class=\"section__title\">{E(Or(_config.About.Title, "About"))}</h2>")
             .Append("<div class=\"about\"><div class=\"about__text\">")
             .Append(_config.About.Content)
             .Append(Skills())
             .Append("</div></div></section>");

        b.Append(Timeline("experience", _config.Experience, i =>
            ($"{E(i.Job)}{(i.Company is "" ? "" : " — " + E(i.Company))}", i.Date, i.Content)));

        b.Append(Timeline("research", _config.Research, i =>
            (i.Url is "" ? E(i.Title) : $"<a href=\"{E(i.Url)}\">{E(i.Title)}</a>"
                + (i.Venue is "" ? "" : " — " + E(i.Venue)),
             string.Join(" · ", new[] { i.Date, i.Kind }.Where(s => s is not "")), i.Content)));

        b.Append(Timeline("education", _config.Education, i =>
            ($"{E(i.Title)}{(i.SchoolName is "" ? "" : " — " + E(i.SchoolName))}", i.Date, i.Content)));

        if (_config.Contact.Enable)
            b.Append($"<section class=\"section section--narrow\" id=\"contact\"><h2 class=\"section__title\">{E(Or(_config.Contact.Title, "Get in touch"))}</h2>")
             .Append($"<p class=\"lede\">{E(_config.Contact.Content)}</p>")
             .Append(_config.Contact.Email is "" ? ""
                 : $"<a class=\"btn\" href=\"mailto:{E(_config.Contact.Email)}\">{E(Or(_config.Contact.ButtonName, "Mail me"))}</a>")
             .Append("</section>");

        return new Page("", _config.Title, HomeDescription(),
            b.ToString(), HomeJsonLd(), _config.About.Image);
    }

    private IEnumerable<Page> Sections(ContentIndex index)
    {
        foreach (var section in index.Posts.Select(p => p.Section).Distinct().OrderBy(s => s))
        {
            var posts = index.Posts.Where(p => p.Section == section).ToList();
            var title = _config.Menu.FirstOrDefault(m =>
                m.Url.Trim('/').Equals(section, StringComparison.OrdinalIgnoreCase))?.Name ?? Capitalise(section);

            var b = new StringBuilder();
            b.Append($"<section class=\"section\"><h1 class=\"section__title\">{E(title)}</h1><div class=\"grid\">");
            foreach (var p in posts)
                b.Append("<article class=\"card\">")
                 .Append($"<h2 class=\"card__title\"><a href=\"{E(p.Section)}/{E(p.Slug)}\">{E(p.Title)}</a></h2>")
                 .Append($"<p class=\"card__meta\"><time datetime=\"{p.Date:yyyy-MM-dd}\">{p.Date:MMM d, yyyy}</time></p>")
                 .Append(p.Description is "" ? "" : $"<p class=\"card__excerpt\">{E(p.Description)}</p>")
                 .Append("</article>");
            b.Append("</div></section>");

            yield return new Page(section, $"{title} — {_person}",
                $"{title} by {_person}. {posts.Count} {(posts.Count == 1 ? "entry" : "entries")}.",
                b.ToString());
        }
    }

    private Page Post(PostMeta meta, PostBody? body, IReadOnlySet<string> serial)
    {
        var heading = Heading(meta);
        var label = serial.Contains(heading)
            ? $"{heading} ({meta.Date:MMM d, yyyy})"
            : heading;

        var b = new StringBuilder("<article class=\"post\">");
        b.Append($"<h1 class=\"post__title\">{E(meta.Title)}</h1>")
         .Append(meta.Description is "" ? "" : $"<p class=\"post__lede\">{E(meta.Description)}</p>")
         .Append($"<p class=\"post__meta\"><time datetime=\"{meta.Date:yyyy-MM-dd}\">{meta.Date:MMM d, yyyy}</time>")
         .Append($" · {meta.ReadTimeMinutes} min read")
         .Append(meta.Author is "" ? "" : $" · {E(meta.Author)}")
         .Append("</p>")
         .Append($"<div class=\"prose\">{body?.Html ?? ""}</div>")
         .Append("</article>");

        return new Page($"{meta.Section}/{meta.Slug}", $"{label} — {_person}",
            Describe(body?.Html ?? "", meta.Description), b.ToString(),
            PostJsonLd(meta), meta.Image, meta.Date);
    }

    private Page Play()
    {
        var b = $"<section class=\"section\"><h1 class=\"section__title\">Play</h1>"
              + $"<p class=\"lede\">Browser games by {E(_person)}, playable in the page.</p></section>";
        return new Page("play", $"Play — {_person}",
            $"Browser games by {_person}, playable in the page.", b);
    }

    // --- fragments -----------------------------------------------------------------------

    /// <summary>
    /// The shell MainLayout renders. Prerendering the content without it would show the article
    /// edge to edge until the runtime loads and then snap it into the column — the same classes
    /// mean the page a visitor sees first is the page they keep.
    /// </summary>
    private string Chrome(string inner)
    {
        var b = new StringBuilder("<div class=\"page\">")
            .Append($"<header class=\"navbar {(_config.Navbar.StickyNavBar ? "navbar--sticky" : "")}\">")
            .Append("<nav class=\"navbar__inner\">")
            .Append($"<a class=\"navbar__brand\" href=\".\">{E(Or(_config.Navbar.BrandName, "Orlo"))}</a>")
            .Append("<ul class=\"navbar__links\">");

        foreach (var m in _config.Menu.OrderBy(m => m.Weight))
            b.Append($"<li><a class=\"navbar__link\" href=\"{E(m.Url.TrimStart('/'))}\">{E(m.Name)}</a></li>");

        b.Append("<li><a class=\"navbar__link\" href=\"play\">Play</a></li>")
         .Append("</ul></nav></header>")
         .Append($"<main class=\"page__body\">{inner}</main>")
         .Append("<footer class=\"footer\"><div class=\"footer__inner\">")
         .Append($"<span class=\"footer__name\">{E(_config.Title)}</span>")
         .Append("<div class=\"footer__social\">");

        foreach (var link in _config.Footer.SocialNetworks)
            b.Append($"<a href=\"{E(link.Url)}\" rel=\"noopener noreferrer\">{E(link.Icon)}</a>");

        return b.Append("</div></div></footer></div>").ToString();
    }

    private string Skills() =>
        !_config.About.SkillsEnable || _config.About.Skills.Count == 0 ? ""
        : $"<h3>{E(Or(_config.About.SkillsTitle, "Skills"))}</h3><ul>"
          + string.Concat(_config.About.Skills.Select(s => $"<li>{E(s)}</li>")) + "</ul>";

    private static string Timeline<T>(string id, SectionConfig<T> section, Func<T, (string Head, string Date, string Body)> row)
    {
        if (!section.Enable || section.Items.Count == 0) return "";

        var b = new StringBuilder($"<section class=\"section\" id=\"{id}\">")
            .Append($"<h2 class=\"section__title\">{E(section.Title)}</h2><ol class=\"timeline\">");

        foreach (var item in section.Items)
        {
            var (head, date, content) = row(item);
            b.Append("<li class=\"timeline__item\"><div class=\"timeline__head\">")
             .Append($"<h3 class=\"timeline__role\">{head}</h3>")
             .Append(date is "" ? "" : $"<p class=\"timeline__date\">{E(date)}</p>")
             .Append("</div>")
             .Append(content is "" ? "" : $"<div class=\"prose\">{content}</div>")
             .Append("</li>");
        }
        return b.Append("</ol></section>").ToString();
    }

    // --- structured data -----------------------------------------------------------------

    private string HomeJsonLd()
    {
        var sameAs = _config.Hero.SocialLinks.Select(s => s.Url)
            .Concat(_config.Footer.SocialNetworks.Select(s => s.Url))
            // "https://github.com/Orlokun?tab=repositories" and "https://github.com/orlokun" are the
            // same profile; sameAs wants the identity, not a particular view of it.
            .Select(u => u.Split('?')[0].TrimEnd('/'))
            .Where(u => u is not "")
            // The same profile is written two ways across hugo.yaml (with and without "www.",
            // and in different case). Group on a normalised key, but publish the URL as written.
            .GroupBy(u => u.Replace("://www.", "://").ToLowerInvariant())
            .Select(g => g.First())
            .ToList();

        var person = new Dictionary<string, object?>
        {
            ["@type"] = "Person",
            ["name"] = _person,
            ["url"] = _baseUrl,
            ["description"] = HomeDescription(),
            ["sameAs"] = sameAs,
        };
        if (_config.About.Image is not "") person["image"] = Absolute(_config.About.Image);

        // Each publication as its own node, so a reader that indexes the page comes away with the
        // works themselves rather than a paragraph mentioning them.
        var works = _config.Research.Items.Select(r =>
        {
            var w = new Dictionary<string, object?>
            {
                ["@type"] = "ScholarlyArticle",
                ["name"] = r.Title,
                ["author"] = new Dictionary<string, object?> { ["@type"] = "Person", ["name"] = _person },
            };
            if (r.Venue is not "") w["publisher"] = new Dictionary<string, object?> { ["@type"] = "Organization", ["name"] = r.Venue };
            if (r.Date is not "") w["datePublished"] = r.Date;
            if (r.Url is not "") w["url"] = r.Url;
            return w;
        }).ToList();

        if (works.Count > 0) person["@id"] = _baseUrl + "/#person";

        var graph = new List<object> { Node("ProfilePage", person) };
        foreach (var w in works)
        {
            w["author"] = new Dictionary<string, object?> { ["@id"] = _baseUrl + "/#person" };
            graph.Add(w);
        }

        return Json(new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@graph"] = graph,
        });
    }

    private static Dictionary<string, object?> Node(string type, Dictionary<string, object?> entity) =>
        new() { ["@type"] = type, ["mainEntity"] = entity };

    private string PostJsonLd(PostMeta meta)
    {
        var node = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = meta.Section is "blogs" ? "BlogPosting" : "Article",
            ["headline"] = meta.Title,
            ["datePublished"] = meta.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["url"] = $"{_baseUrl}/{meta.Section}/{meta.Slug}",
            ["author"] = new Dictionary<string, object?>
            {
                ["@type"] = "Person",
                ["name"] = meta.Author is "" ? _person : meta.Author,
                ["url"] = _baseUrl,
            },
        };
        if (meta.Description is not "") node["description"] = meta.Description;
        if (meta.Image is not "") node["image"] = Absolute(meta.Image);
        if (meta.Tags.Count > 0) node["keywords"] = string.Join(", ", meta.Tags);
        return Json(node);
    }

    private static string Json(object value) =>
        JsonSerializer.Serialize(value, new JsonSerializerOptions
        {
            // The payload sits inside a <script> element, so "<" and "&" must not be escaped into
            // entities, and anything that could close the element early must not survive.
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = false,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        }).Replace("</", "<\\/");

    // --- output --------------------------------------------------------------------------

    private void Write(string outDir, Page page)
    {
        var html = Render(page);

        // Two files per route, because which one a static host serves for an extensionless URL is
        // not something this build can verify: "products/calimaco.html" answers /products/calimaco
        // directly, and "products/calimaco/index.html" answers it after the host redirects to the
        // trailing-slash form. Both carry the same canonical, so only one URL is ever indexed.
        if (page.Route is "")
        {
            File.WriteAllText(Path.Combine(outDir, "index.html"), html);
            return;
        }

        var flat = Path.Combine(outDir, page.Route.Replace('/', Path.DirectorySeparatorChar) + ".html");
        Directory.CreateDirectory(Path.GetDirectoryName(flat)!);
        File.WriteAllText(flat, html);

        var nested = Path.Combine(outDir, page.Route.Replace('/', Path.DirectorySeparatorChar), "index.html");
        Directory.CreateDirectory(Path.GetDirectoryName(nested)!);
        File.WriteAllText(nested, html);
    }

    private string Render(Page page)
    {
        var canonical = page.Route is "" ? _baseUrl + "/" : $"{_baseUrl}/{page.Route}";
        var image = page.Image is null or "" ? "" : Absolute(page.Image);

        var head = new StringBuilder()
            .Append($"<link rel=\"canonical\" href=\"{E(canonical)}\" />")
            .Append($"<meta property=\"og:type\" content=\"{(page.Modified is null ? "website" : "article")}\" />")
            .Append($"<meta property=\"og:title\" content=\"{E(page.Title)}\" />")
            .Append($"<meta property=\"og:description\" content=\"{E(page.Description)}\" />")
            .Append($"<meta property=\"og:url\" content=\"{E(canonical)}\" />")
            .Append($"<meta property=\"og:site_name\" content=\"{E(_config.Title)}\" />")
            .Append(image is "" ? "" : $"<meta property=\"og:image\" content=\"{E(image)}\" />")
            .Append($"<meta name=\"twitter:card\" content=\"{(image is "" ? "summary" : "summary_large_image")}\" />")
            .Append(page.JsonLd is null ? ""
                : $"<script type=\"application/ld+json\">{page.JsonLd}</script>")
            .ToString();

        var html = _template;

        html = Replace(html, "<title>", "</title>", E(page.Title));
        html = ReplaceAttr(html, "name=\"description\" content=\"", E(page.Description));
        html = html.Replace(HeadMark, head);

        var open = html.IndexOf(BodyOpen, StringComparison.Ordinal) + BodyOpen.Length;
        var close = html.IndexOf(BodyClose, StringComparison.Ordinal);
        return html[..open] + Chrome(page.Body) + html[close..];
    }

    private static string Replace(string html, string open, string close, string value)
    {
        var a = html.IndexOf(open, StringComparison.Ordinal);
        var b = html.IndexOf(close, a, StringComparison.Ordinal);
        if (a < 0 || b < 0) throw new InvalidOperationException($"index.html has no {open}…{close}");
        return html[..(a + open.Length)] + value + html[b..];
    }

    private static string ReplaceAttr(string html, string prefix, string value)
    {
        var a = html.IndexOf(prefix, StringComparison.Ordinal);
        if (a < 0) throw new InvalidOperationException($"index.html has no {prefix}");
        var b = html.IndexOf('"', a + prefix.Length);
        return html[..(a + prefix.Length)] + value + html[b..];
    }

    private void WriteSitemap(string outDir, IEnumerable<Page> pages)
    {
        var b = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n")
            .Append("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");

        foreach (var p in pages)
        {
            b.Append("  <url><loc>")
             .Append(E(p.Route is "" ? _baseUrl + "/" : $"{_baseUrl}/{p.Route}"))
             .Append("</loc>");
            if (p.Modified is { } m) b.Append($"<lastmod>{m:yyyy-MM-dd}</lastmod>");
            b.Append("</url>\n");
        }

        File.WriteAllText(Path.Combine(outDir, "sitemap.xml"), b.Append("</urlset>\n").ToString());
    }

    private void WriteRobots(string outDir) =>
        // Nothing is disallowed: the point of the prerender is to be read, by search engines and by
        // the crawlers that feed language models alike.
        File.WriteAllText(Path.Combine(outDir, "robots.txt"),
            $"User-agent: *\nAllow: /\n\nSitemap: {_baseUrl}/sitemap.xml\n");

    // --- helpers -------------------------------------------------------------------------

    private string Absolute(string url) =>
        url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? url : $"{_baseUrl}/{url.TrimStart('/')}";

    /// <summary>A post's title without the trailing punctuation some of them carry.</summary>
    private static string Heading(PostMeta meta) => meta.Title.Trim().TrimEnd('-', ' ').Trim();

    private static string Or(string value, string fallback) => value is "" ? fallback : value;

    private static string Capitalise(string s) => s is "" ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Falls back to the opening of a body when no description is set.</summary>
    private static string Describe(string html, string fallback) =>
        fallback is not "" ? Collapse(fallback) : Summarise(html, 200);

    /// <summary>
    /// The site-wide description in hugo.yaml is a label ("Orlando's Portfolio"), which tells a
    /// search result nothing. The About bio is the one place that says what the work actually is,
    /// so the home page leads with it and keeps the configured description as a fallback.
    /// </summary>
    private string HomeDescription()
    {
        var bio = Summarise(_config.About.Content, 180);
        return bio is not "" ? bio : Collapse(_config.Description);
    }

    /// <summary>Plain text from rendered HTML, cut to a whole word.</summary>
    private static string Summarise(string html, int max)
    {
        var text = Collapse(System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " "));
        if (text.Length <= max) return text;

        var cut = text[..max];
        var space = cut.LastIndexOf(' ');
        return (space > 0 ? cut[..space] : cut).TrimEnd(',', '.', ';', ':') + "…";
    }

    private static string Collapse(string s) =>
        WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ")).Trim();

    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    private sealed record Page(
        string Route,
        string Title,
        string Description,
        string Body,
        string? JsonLd = null,
        string? Image = null,
        DateTimeOffset? Modified = null);
}

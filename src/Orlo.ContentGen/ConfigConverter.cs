using Markdig;
using Orlo.Content;

namespace Orlo.ContentGen;

/// <summary>Projects <c>hugo.yaml</c> onto the strongly-typed <see cref="SiteConfig"/>.</summary>
internal sealed class ConfigConverter(MarkdownPipeline markdown)
{
    public SiteConfig Convert(object? root)
    {
        var p = Yaml.Get(root, "params");

        return new SiteConfig
        {
            Title = Yaml.Str(root, "title"),
            BaseUrl = Yaml.Str(root, "baseURL"),
            Description = Yaml.Str(p, "description"),
            Favicon = AssetPath.Normalize(Yaml.Str(p, "favicon")),
            Navbar = new NavbarConfig
            {
                BrandName = Yaml.Str(p, "navbar", "brandName"),
                StickyNavBar = Yaml.Bool(p, "navbar", "stickyNavBar", "enable"),
                DisableSearch = Yaml.Bool(p, "navbar", "disableSearch"),
            },
            Menu = ConvertMenu(root),
            Hero = ConvertHero(p),
            About = ConvertAbout(p),
            Experience = ConvertExperience(p),
            Education = ConvertEducation(p),
            Research = ConvertResearch(p),
            Contact = new ContactConfig
            {
                Enable = Yaml.Bool(p, "contact", "enable"),
                Title = Yaml.Str(p, "contact", "title"),
                Content = Yaml.Str(p, "contact", "content"),
                Email = Yaml.Str(p, "contact", "email"),
                ButtonName = Yaml.Str(p, "contact", "btnName"),
            },
            Footer = new FooterConfig
            {
                Copyright = Yaml.Str(p, "terms", "copyright"),
                SocialNetworks = ConvertFooterSocials(p),
            },
        };
    }

    private static List<MenuItem> ConvertMenu(object? root) =>
        Yaml.List(root, "Menus", "main")
            .Select(item => new MenuItem
            {
                Identifier = Yaml.Str(item, "identifier"),
                Name = Yaml.Str(item, "name"),
                Title = Yaml.Str(item, "title"),
                Url = Yaml.Str(item, "url"),
                Weight = int.TryParse(Yaml.Str(item, "weight"), out var w) ? w : 0,
            })
            .OrderBy(m => m.Weight)
            .ToList();

    private static HeroConfig ConvertHero(object? p)
    {
        var hero = Yaml.Get(p, "hero");
        var button = Yaml.Get(hero, "button");

        return new HeroConfig
        {
            Enable = Yaml.Bool(hero, "enable"),
            Intro = Yaml.Str(hero, "intro"),
            Title = Yaml.Str(hero, "title"),
            Subtitle = Yaml.Str(hero, "subtitle"),
            Content = Yaml.Str(hero, "content"),
            Image = AssetPath.Normalize(Yaml.Str(hero, "image")),
            RoundImage = Yaml.Bool(hero, "bottomImage", "roundImage"),
            Button = Yaml.Bool(button, "enable")
                ? new HeroButton
                {
                    Name = Yaml.Str(button, "name"),
                    Url = AssetPath.Normalize(Yaml.Str(button, "url")),
                    Download = Yaml.Bool(button, "download"),
                    NewPage = Yaml.Bool(button, "newPage"),
                }
                : null,
            SocialLinks = Yaml.List(hero, "socialLinks", "fontAwesomeIcons")
                .Select(i => new SocialLink { Icon = Yaml.Str(i, "icon"), Url = Yaml.Str(i, "url") })
                .ToList(),
        };
    }

    private AboutConfig ConvertAbout(object? p)
    {
        var about = Yaml.Get(p, "about");
        return new AboutConfig
        {
            Enable = Yaml.Bool(about, "enable"),
            Title = Yaml.Str(about, "title"),
            Image = AssetPath.Normalize(Yaml.Str(about, "image")),
            Content = AssetPath.NormalizeHtml(Markdown.ToHtml(Yaml.Str(about, "content"), markdown)),
            SkillsEnable = Yaml.Bool(about, "skills", "enable"),
            SkillsTitle = Yaml.Str(about, "skills", "title"),
            Skills = Yaml.Strings(about, "skills", "items"),
        };
    }

    private SectionConfig<ExperienceItem> ConvertExperience(object? p)
    {
        var node = Yaml.Get(p, "experience");
        return new SectionConfig<ExperienceItem>
        {
            Enable = Yaml.Bool(node, "enable"),
            Title = Yaml.Str(node, "title"),
            Items = Yaml.List(node, "items").Select(i =>
            {
                var link = Yaml.Get(i, "featuredLink");
                return new ExperienceItem
                {
                    Job = Yaml.Str(i, "job"),
                    Company = Yaml.Str(i, "company"),
                    CompanyUrl = Yaml.Str(i, "companyUrl"),
                    Date = Yaml.Str(i, "date"),
                    Content = AssetPath.NormalizeHtml(Markdown.ToHtml(Yaml.Str(i, "content"), markdown)),
                    FeaturedLink = Yaml.Bool(link, "enable") && Yaml.Str(link, "url").Length > 0
                        ? new FeaturedLink { Name = Yaml.Str(link, "name"), Url = Yaml.Str(link, "url") }
                        : null,
                };
            }).ToList(),
        };
    }

    private SectionConfig<EducationItem> ConvertEducation(object? p)
    {
        var node = Yaml.Get(p, "education");
        return new SectionConfig<EducationItem>
        {
            Enable = Yaml.Bool(node, "enable"),
            Title = Yaml.Str(node, "title"),
            Items = Yaml.List(node, "items").Select(i => new EducationItem
            {
                Title = Yaml.Str(i, "title"),
                SchoolName = Yaml.Str(i, "school", "name"),
                SchoolUrl = Yaml.Str(i, "school", "url"),
                Date = Yaml.Str(i, "date"),
                Gpa = Yaml.Str(i, "GPA"),
                Content = AssetPath.NormalizeHtml(Markdown.ToHtml(Yaml.Str(i, "content"), markdown)),
            }).ToList(),
        };
    }

    private SectionConfig<ResearchItem> ConvertResearch(object? p)
    {
        var node = Yaml.Get(p, "research");
        return new SectionConfig<ResearchItem>
        {
            Enable = Yaml.Bool(node, "enable"),
            Title = Yaml.Str(node, "title"),
            Items = Yaml.List(node, "items").Select(i => new ResearchItem
            {
                Title = Yaml.Str(i, "title"),
                Venue = Yaml.Str(i, "venue"),
                Date = Yaml.Str(i, "date"),
                Kind = Yaml.Str(i, "kind"),
                Url = Yaml.Str(i, "url"),
                Content = AssetPath.NormalizeHtml(Markdown.ToHtml(Yaml.Str(i, "content"), markdown)),
            }).ToList(),
        };
    }

    /// <summary>
    /// The footer lists networks as <c>name: url</c> pairs rather than the icon/url shape the
    /// hero uses, so map each known name onto its Font Awesome class.
    /// </summary>
    private static List<SocialLink> ConvertFooterSocials(object? p)
    {
        if (Yaml.Get(p, "footer", "socialNetworks") is not IDictionary<object, object> map)
            return [];

        return map
            .Where(kv => kv.Value is string s && s.Length > 0)
            .Select(kv => new SocialLink
            {
                Icon = $"fab fa-{kv.Key}",
                Url = (string)kv.Value,
            })
            .ToList();
    }
}

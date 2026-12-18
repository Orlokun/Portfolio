using System.Text.Json.Serialization;

namespace Orlo.Content;

/// <summary>
/// Site-wide configuration, generated from <c>OrloSite/hugo.yaml</c> at build time so the
/// Hugo site and the Blazor site keep rendering from a single source of truth.
/// </summary>
public sealed class SiteConfig
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string Favicon { get; set; } = "";
    public NavbarConfig Navbar { get; set; } = new();
    public List<MenuItem> Menu { get; set; } = [];
    public HeroConfig Hero { get; set; } = new();
    public AboutConfig About { get; set; } = new();
    public SectionConfig<ExperienceItem> Experience { get; set; } = new();
    public SectionConfig<EducationItem> Education { get; set; } = new();
    public SectionConfig<ResearchItem> Research { get; set; } = new();
    public ContactConfig Contact { get; set; } = new();
    public FooterConfig Footer { get; set; } = new();
}

public sealed class NavbarConfig
{
    public string BrandName { get; set; } = "";
    public bool StickyNavBar { get; set; } = true;
    public bool DisableSearch { get; set; }
}

public sealed class MenuItem
{
    public string Identifier { get; set; } = "";
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public int Weight { get; set; }
}

public sealed class HeroConfig
{
    public bool Enable { get; set; }
    public string Intro { get; set; } = "";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Content { get; set; } = "";
    public string Image { get; set; } = "";
    public bool RoundImage { get; set; }
    public HeroButton? Button { get; set; }
    public List<SocialLink> SocialLinks { get; set; } = [];
}

public sealed class HeroButton
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public bool Download { get; set; }
    public bool NewPage { get; set; }
}

public sealed class SocialLink
{
    /// <summary>Font Awesome class, e.g. <c>fab fa-github</c>.</summary>
    public string Icon { get; set; } = "";
    public string Url { get; set; } = "";
}

public sealed class AboutConfig
{
    public bool Enable { get; set; }
    public string Title { get; set; } = "";
    public string Image { get; set; } = "";
    /// <summary>Rendered HTML — the source is markdown in hugo.yaml.</summary>
    public string Content { get; set; } = "";
    public bool SkillsEnable { get; set; }
    public string SkillsTitle { get; set; } = "";
    public List<string> Skills { get; set; } = [];
}

public sealed class SectionConfig<T>
{
    public bool Enable { get; set; }
    public string Title { get; set; } = "";
    public List<T> Items { get; set; } = [];
}

public sealed class ExperienceItem
{
    public string Job { get; set; } = "";
    public string Company { get; set; } = "";
    public string CompanyUrl { get; set; } = "";
    public string Date { get; set; } = "";
    public string Content { get; set; } = "";
    public FeaturedLink? FeaturedLink { get; set; }
}

public sealed class EducationItem
{
    public string Title { get; set; } = "";
    public string SchoolName { get; set; } = "";
    public string SchoolUrl { get; set; } = "";
    public string Date { get; set; } = "";
    public string Gpa { get; set; } = "";
    public string Content { get; set; } = "";
}

/// <summary>
/// A single published work: a paper, an article, a translation or an edition.
///
/// <remarks>
/// These were previously sub-bullets inside the education entries, which put them below five
/// industry roles and three degrees. They are the strongest evidence on the site, so they get a
/// section of their own.
/// </remarks>
/// </summary>
public sealed class ResearchItem
{
    public string Title { get; set; } = "";
    /// <summary>Journal, magazine or publisher the work appeared in.</summary>
    public string Venue { get; set; } = "";
    public string Date { get; set; } = "";
    /// <summary>Short label, e.g. <c>Peer-reviewed paper</c>. Rendered beside the date.</summary>
    public string Kind { get; set; } = "";
    public string Url { get; set; } = "";
    /// <summary>Optional note, rendered as HTML. The source is markdown in hugo.yaml.</summary>
    public string Content { get; set; } = "";
}

public sealed class FeaturedLink
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
}

public sealed class ContactConfig
{
    public bool Enable { get; set; }
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public string Email { get; set; } = "";
    public string ButtonName { get; set; } = "";
}

public sealed class FooterConfig
{
    public string Copyright { get; set; } = "";
    public List<SocialLink> SocialNetworks { get; set; } = [];
}

using System.Text.RegularExpressions;

namespace Orlo.ContentGen;

/// <summary>
/// Rewrites site-absolute asset paths so they resolve against the page's &lt;base href&gt;.
/// </summary>
/// <remarks>
/// Hugo's content refers to assets as "/images/portrait.jpg". That only works when the site is
/// served from a domain root, and breaks anywhere it is served from a subdirectory — which is
/// exactly what GitHub Pages does before a custom domain is attached. Dropping the leading
/// slash makes the browser resolve the path against &lt;base href&gt; instead, which is correct
/// in both cases.
/// </remarks>
internal static partial class AssetPath
{
    /// <summary>Rewrites a single path value, leaving absolute URLs and anchors alone.</summary>
    public static string Normalize(string path) =>
        path.StartsWith('/') && !path.StartsWith("//", StringComparison.Ordinal)
            ? path[1..]
            : path;

    /// <summary>Rewrites every site-absolute src and href in a block of rendered HTML.</summary>
    public static string NormalizeHtml(string html) =>
        AbsoluteAttribute().Replace(html, "$1=\"");

    // Matches src="/... and href="/..., but not protocol-relative "//host/..." URLs.
    [GeneratedRegex("""\b(src|href)="/(?!/)""")]
    private static partial Regex AbsoluteAttribute();
}

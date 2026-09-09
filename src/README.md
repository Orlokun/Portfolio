# Orlo — Blazor WebAssembly port

The portfolio, translated from Hugo to C#. It is a **Blazor WebAssembly** app: everything runs
in the browser and the whole site publishes as static files, exactly like the Hugo site does
today — no server, no container, no runtime cost. That choice is what makes playable games
possible, because a game loop cannot afford a network round trip per frame.

The Hugo site under `../OrloSite` is untouched and still builds. Posts stay authored as
markdown there; this app reads the same sources.

## Projects

| Project | What it is |
| --- | --- |
| `Orlo.Content` | Models for the site config and posts, plus a source-generated JSON context. No dependencies. |
| `Orlo.ContentGen` | Build-time tool. Reads `OrloSite/hugo.yaml` and `OrloSite/content/**/*.md`, writes static JSON. |
| `Orlo.Games` | Game host: the loop, canvas drawing, input, and the games themselves. |
| `Orlo.Web` | The Blazor WebAssembly app. |

## Running it

```bash
dotnet run --project src/Orlo.Web        # http://localhost:5000
dotnet publish src/Orlo.Web -c Release   # static output in bin/Release/net8.0/publish/wwwroot
```

Publish output is a plain folder of static files. `_redirects` covers Netlify and Cloudflare
Pages; `404.html` and `.nojekyll` cover GitHub Pages. Both make deep links such as
`/blogs/wrongdev_010` resolve, since the host has no route for them and the app resolves them
client-side.

## Content

`Orlo.ContentGen` runs automatically as part of building `Orlo.Web`, and re-runs whenever
`hugo.yaml` or any markdown file changes. It produces:

```
wwwroot/content/site.json                 # hugo.yaml, projected onto SiteConfig
wwwroot/content/index.json                # every published post's front matter
wwwroot/content/posts/<section>/<slug>.json   # one post's rendered HTML + table of contents
```

That output is generated, so it is gitignored rather than committed.

Adding a post is unchanged from Hugo: drop a markdown file into `OrloSite/content/<section>/`.
Slugs match Hugo's (the lowercased filename), so existing URLs keep working. `draft: true`
still excludes a post.

Images and documents are served straight from `OrloSite/static/` — the build links them into
the published output at their current paths, so `/images/...` URLs in posts keep resolving and
nothing is duplicated on disk.

## Adding a game

A game is one class. Implement `IGame`:

```csharp
internal sealed class MyGame : IGame
{
    public void Initialize(GameContext context) { }
    public void Update(GameTime time, InputState input) { }
    public void Render(Canvas2D canvas) { }
}
```

Then add an entry to `GameCatalog.All`. It appears at `/play` and `/play/{id}` immediately, and
any post can embed it by naming the id in its front matter:

```yaml
game: breakout
```

`Games/BreakoutGame.cs` is the worked example: keyboard and pointer input, a fixed-step
simulation, collision, and a HUD.

### How the loop works

The browser drives it. Each animation frame calls into .NET once with the input snapshot; the
game updates and records its drawing; the frame's draw calls go back over in a single call.

That batching is the reason it is fast. A JS interop call is not free, and a small game issues
hundreds of draw calls a frame — enough to dominate the frame budget if each crossed the
boundary on its own. `Canvas2D` records calls into a flat number buffer instead (an opcode
followed by its arguments, with strings in a side table), so the cost per frame is two
boundary crossings no matter how much is drawn. The buffers are reused, so a game in steady
state allocates nothing to draw.

Two details worth knowing if you extend it:

- **Opcodes are mirrored** in `Canvas2D.cs` and `wwwroot/orlo-games.js`. Adding a drawing call
  means adding it to both, in the same order.
- **Keys are indexes, not names.** The host sends `GameKeys.Codes` to the browser at start-up
  and gets back indexes into it, so a key can be added to the enum without touching the
  JavaScript. Brief taps are latched for one frame, so a press and release between two frames
  is still seen by `InputState.WasPressed`.

The canvas takes keyboard focus on click, which is deliberate: a game embedded in a blog post
must not swallow the arrow keys while someone is scrolling past it.

# Brand & Icon Assets

All icons in `Shmuelie.Dsc` use **SVG as the master source format** and follow a unified visual language:

- **Base motif**: A Cobalt Blue rounded-square plate (`128×128` viewBox, transparent background) with three declarative configuration layers, designed for legibility on both light and dark surfaces and down to `16×16` / `32×32`.
- **Distinct package badges**: Each NuGet package carries a complementary bottom-right circular badge with a simple geometric glyph (no text) so packages are immediately recognizable both as part of the `Shmuelie.Dsc` family and as individual packages in NuGet Gallery search results.

## Directory Layout

| Path | Purpose |
| --- | --- |
| `assets/logo.svg` | Documentation website navbar logo (`_appLogoPath` in DocFX `modern` template). |
| `assets/logo.png` | 128×128 rasterized website logo (optional fallback). |
| `assets/favicon.svg` | Simplified high-contrast favicon optimized for `16×16` clarity (modern browsers). |
| `assets/favicon.ico` | Multi-size ICO container (`16×16`, `32×32`, `48×48`) for legacy browsers (`_appFaviconPath`). |
| `assets/apple-touch-icon.png` | Generated `180×180` PNG served at `images/apple-touch-icon.png` for iOS home-screen bookmarks. |
| `assets/social-preview.svg` | Master SVG source for the `1200×630` Open Graph / Twitter Card social preview image. |
| `assets/social-preview.png` | Generated `1200×630` PNG served at `images/social-preview.png` on the DocFX site. |
| `assets/packages/<PackageId>.svg` | Master SVG source for each NuGet package icon. |
| `assets/packages/<PackageId>.png` | Generated `128×128` PNG (`PackageIcon`) packed into each `.nupkg`. |

## Current Package Icons

| Package | Category | Badge Accent | Glyph |
| --- | --- | --- | --- |
| `Shmuelie.Dsc.Json` | Core | Cyan (`#0891B2`) | Curly braces (`{ }`) |
| `Shmuelie.Dsc.Cli` | Core | Emerald (`#059669`) | Execute chevron (`▶`) |
| `Shmuelie.Dsc.Yaml` | Core | Magenta (`#A21CAF`) | Indented YAML hierarchy |
| `Shmuelie.Dsc.JsonRpc.Server` | Core | Amber (`#D97706`) | Server rack nodes |
| `Shmuelie.Dsc.JsonRpc.Client` | Core | Rose (`#DB2777`) | Bidirectional RPC arrows (`⇄`) |
| `Shmuelie.Dsc.Hosting` | Core | Sky (`#0284C7`) | Radial host hub |
| `Shmuelie.Dsc.ExportMatcher` | Core | Teal (`#0D9488`) | Overlapping comparison rings |
| `Shmuelie.Dsc.Resources` | Core | Indigo (`#4F46E5`) | 2×2 resource blocks |
| `Shmuelie.Dsc.ResourceGen` | CLI Tool | Orange (`#EA580C`) | Code-generation bolt |
| `Shmuelie.Dsc.ResourceGen.Build` | MSBuild Task | Burnt Orange (`#B45309`) | Build gear cog |
| `Shmuelie.Dsc.SchemaGen` | Source Generator | Violet (`#6B21A8`) | Schema document lines |
| `Shmuelie.Dsc.Resources.WinGet` | Provider | Sky Blue (`#0284C7`) | Package download arrow |
| `Shmuelie.Dsc.Resources.PSResourceGet` | Provider | Royal Blue (`#1D4ED8`) | Terminal prompt (`>_`) |
| `Shmuelie.Dsc.Resources.VisualStudio` | Provider | Violet (`#7C3AED`) | Folded prism ribbon |
| `Shmuelie.Dsc.Resources.Appx` | Provider | Azure (`#0369A1`) | Isometric package cube |
| `Shmuelie.Dsc.Resources.Git` | Provider | Coral (`#E5482B`) | 3-node branch graph |
| `Shmuelie.Dsc.Resources.FileSystem` | Provider | Gold (`#D97706`) | Local folder silhouette |
| `Shmuelie.Dsc.Resources.WindowsUpdate` | Provider | Green (`#15803D`) | Circular refresh arrow |
| `Shmuelie.Dsc.Resources.WindowsDeveloper` | Provider | Purple (`#6D28D9`) | Developer code chevrons (`</>`) |
| `Shmuelie.Dsc.Resources.Shmuelie.FileSystem` | Provider | Amber (`#B45309`) | Outlined folder bar |
| `Shmuelie.Dsc.Tools.FileSystem` | CLI Tool | Orange (`#C2410C`) | Checked folder |
| `Shmuelie.Dsc.Resources.Shmuelie.DevTools` | Provider | Emerald (`#047857`) | Terminal prompt (`>_`) |
| `Shmuelie.Dsc.Tools.DevTools` | CLI Tool | Teal (`#0F766E`) | Crossed developer tools |
| `Shmuelie.Dsc.Resources.Shmuelie.Windows` | Provider | Blue (`#1D4ED8`) | Four-pane window grid |
| `Shmuelie.Dsc.Tools.Windows` | CLI Tool | Indigo (`#4338CA`) | Checked window grid |

## Regenerating Icons or Adding a New Package Icon

1. To add an icon for a new package (e.g., `Shmuelie.Dsc.Yaml`), copy an existing SVG under `assets/packages/` to `assets/packages/<NewPackageId>.svg`, pick a distinct badge gradient and crisp geometric glyph (no text, legible at `32×32`), and keep the shared base plate and declarative bars unchanged.
2. Run the rasterization script from the repository root:
   ```powershell
   ./eng/assets/Build-Icons.ps1
   ```
   The script automatically discovers `resvg`, `rsvg-convert`, `inkscape`, ImageMagick (`magick`), or headless Microsoft Edge / Chrome to render exact transparent `128×128` PNGs for `assets/logo.svg` and every `assets/packages/*.svg`, plus a multi-size (`16`, `32`, `48`) `assets/favicon.ico` from `assets/favicon.svg`.
3. Verify each generated PNG is `128×128` and well under NuGet's 1 MB limit, and commit both the SVG source and generated PNG/ICO outputs.

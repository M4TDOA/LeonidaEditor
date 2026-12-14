# Roadmap

## 1.0: Windows (now)

- PS5 and Xbox Series X|S story saves
- Native pages for money and ammo, weapons, garage, teleport, player, cheats and progress, and the PS5 send-back
- Per-user installer and portable zip

## Next for Windows

- Code signing, so SmartScreen stops warning (SignPath Foundation is free for open-source projects)
- In-app update check against this repository's releases
- More native screens: wardrobe and outfits, paint and car mods, collectibles one by one
- French translation (the app is English-only today)

## macOS and Linux

The project is already split to make this possible:

| Part | Today | macOS / Linux plan |
|---|---|---|
| `LeonidaEditor.Core` (engine host, API client, state, security rules) | .NET, runs on any OS, tested on Linux in CI | Reused as is |
| App UI | WPF, Windows only | Port the screens to **Avalonia UI** (cross-platform XAML, close to WPF) as a new `src/LeonidaEditor.Desktop` project |
| Job object (ends the engine if the app crashes) | Windows API | The engine's stdin lifeline already covers this on macOS and Linux |
| Engine | Bundled embeddable Python | Bundle Python from **python-build-standalone** for macOS (arm64, x64) and Linux (x64) |
| PS5 transfer | Works | The engine already supports macOS and Linux |
| Xbox cloud saves | Works | **Windows only**: it relies on the Xbox app |
| Packaging | Inno Setup installer and zip | macOS: signed and notarized `.dmg`. Linux: AppImage and `.tar.gz` |

CI would add `macos-latest` and `ubuntu-latest` build jobs that produce those packages alongside the Windows ones.
Legal requirements are the same on every platform; see [LEGAL.md](LEGAL.md), section 8.

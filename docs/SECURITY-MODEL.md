# Security model

Leonida Editor runs code that handles people's saves and talks to online services
for them, so it's built to give the least access needed at each layer. Each
measure below says what it protects against.

## The app

| Measure | Against |
|---|---|
| `asInvoker` manifest: never elevated, no UAC prompt | A compromise of the app gaining administrator rights. |
| Per-user install to `%LOCALAPPDATA%\Programs` and data to `%LOCALAPPDATA%\LeonidaEditor` | Writing to protected locations; other users of the PC. |
| Single instance per user (named mutex) | Two engines fighting over the PS5 transfer ports. |
| Self-contained .NET, ReadyToRun, deterministic CI builds | Depending on a runtime the user might not have or update. |
| Warnings as errors, .NET analyzers at `latest-recommended`, CodeQL | Common coding mistakes (disposal, crypto misuse, injection). |

## The engine process

`LeonidaEditor.Core/Engine/EngineHost.cs` starts the bundled save engine with:

| Measure | Against |
|---|---|
| Listens on `127.0.0.1` only, on a port the OS picks at random | Other devices on the network reaching the editor. |
| A 256-bit token from `RandomNumberGenerator`, new at every start, held only in memory | Other programs and other Windows users on the same PC calling the engine. The engine refuses any request without it (403). |
| `-E -s` and a cleaned environment (`PYTHONPATH`, `PYTHONHOME`, `PYTHONSTARTUP` … and the engine's own debug variables removed) | Code being loaded from outside the install through environment variables or user site-packages. |
| Job object with *kill on job close*, plus the engine's stdin lifeline | Engine, curl or PowerShell helpers left running after a crash or force-quit. |
| Engine auto-update turned off | The engine replacing its own files; Leonida Editor updates it by shipping a reviewed release. |
| No `build.json` and no `relay.token` shipped | The engine treating the install as an official upstream build. |
| HttpClient with no proxy, no redirects, no cookies | Requests or the token leaving loopback. |
| Engine log scrubbed of the token | The token leaking through log files people attach to bug reports. |

## No web page inside the app

Every screen is native WPF. The engine's own web page isn't shipped or shown, so there is no embedded browser to
lock down. The app opens a web page only in the user's default browser, after asking, and only for a short list of
https sites (`ExternalLinks`: GitHub, GarlicSaves, Xbox and Microsoft support, the GPL). Everything else is refused.

## The supply chain

| Measure | Against |
|---|---|
| `nuget.config`: one source, package source mapping | Dependency confusion. |
| Exact package versions pinned centrally, NuGet audit at every restore | Unplanned package upgrades; known-vulnerable packages. |
| Python embeddable zip checked against a SHA-256 from python.org, and `python.exe`'s Authenticode signer checked | A tampered Python download. |
| Engine packages installed with `pip --require-hashes --only-binary` | A tampered or source-built wheel. |
| Engine pinned as a git submodule at a reviewed commit | Unreviewed engine changes reaching users. |
| CI with read-only token by default, `persist-credentials: false`; only the release job may write | A compromised step pushing code or releases. |
| Releases: SHA256SUMS.txt, GitHub build-provenance attestation, optional Authenticode signing; draft releases reviewed before publishing | Users running a tampered download. |

## What Leonida Editor can't protect

- What GarlicSaves and Microsoft do with what's sent to them. The README says what leaves the PC.
- Bugs in the engine's save editing. Backups are made first, and edits the engine marks experimental can break a save.
- A PC that's already compromised.

## Updates and diagnostics

| Measure | Against |
|---|---|
| The update check is one GET to GitHub's public releases API, with no identifier; it can be turned off | Tracking through update requests. |
| A newer version is only announced; the app opens its GitHub page and never downloads or runs anything itself | A hijacked update channel installing code. Links outside this repository's releases are ignored. |
| Copy diagnostics removes IP addresses, e-mail addresses, long account numbers (XUIDs), tokens, keys and the Windows user name before anything reaches the clipboard | Personal details leaking in bug reports. |
| Dependabot watches NuGet packages, GitHub Actions and the engine submodule weekly | Running with known-vulnerable or outdated dependencies. |
| Every CI build starts the real app and opens every page in light and dark themes (`--smoke`) | Shipping a build that crashes on start or on a page. |
| Codacy/Semgrep security scan config in `.codacy/`; reviewed exceptions are marked `nosemgrep` with the reason | Injection and unsafe-API mistakes. |

# Building Leonida Editor

## What you need

- Windows 10 or 11 x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (see `global.json`)
- [PowerShell 7](https://learn.microsoft.com/powershell/) (`winget install Microsoft.PowerShell`)
- Python 3.14 on PATH, only to run `pip` (`winget install Python.Python.3.14`)
- For the installer: Inno Setup 6 (`winget install JRSoftware.InnoSetup`)

## Build

```powershell
git clone --recurse-submodules https://github.com/M4TDOA/LeonidaEditor.git
cd Leonida Editor
pwsh build/build.ps1
```

`build.ps1` runs the tests, publishes the app self-contained for win-x64,
copies the engine, adds the embeddable Python (checking its SHA-256 and its
signature) and the engine's packages (by hash), then writes to `out/dist`:

- `LeonidaEditor-<version>-windows-x64-setup.exe`
- `LeonidaEditor-<version>-windows-x64-portable.zip`
- `SHA256SUMS.txt`

Options: `-Version 1.2.3`, `-SkipTests`, `-SkipInstaller`, `-Sign`.

## Run from Visual Studio

Build once with `build.ps1` so `out/LeonidaEditor/engine` and `out/LeonidaEditor/python`
exist. Debug builds look there when the engine isn't next to `LeonidaEditor.exe`,
so F5 works after that. DevTools are on in Debug builds only.

## Layout

```
src/LeonidaEditor.Core/   engine host, API client, state model, security rules (any OS)
src/LeonidaEditor/        WPF app: views, view models, embedded editor
tests/                 xUnit tests for the core library
engine/                save engine (git submodule, upstream)
build/                 build, signing and installer scripts, pinned hashes
docs/                  user guides, legal guide, roadmap, design rules, security model, this file
tools/make_icon.py     draws the app icon (src/LeonidaEditor/Assets/app.ico) and the README icon
tools/render_screens.py  renders the screen images in docs/images with sample data
tools/brand_engine.py    names the PS5 transfer "Leonida Editor" in the build (see LEGAL.md, section 2)
```

How the pieces fit: `LeonidaEditor.exe` starts `python\python.exe engine\engine\main.py`
on a random loopback port with a fresh token (`EngineHost`). The native
pages call the engine's JSON API (`EngineClient`, documented in the engine's
`docs/API.md`) and poll `/api/state` once a second. Every screen is native;
the engine's web page isn't shipped.

## Updating the engine

```powershell
git -C engine fetch --tags
git -C engine checkout v1.61.0      # the release you reviewed
git add engine
```

Then:

1. Read the engine's changelog and its `docs/API.md` changes. Update `EngineClient`, `EngineState` and `ErrorText` if endpoints, fields or error codes moved.
2. If the engine's `requirements.txt` changed, regenerate the hashes:
   ```powershell
   python -m pip download --only-binary=:all: --platform win_amd64 --implementation cp --python-version 314 -r engine/requirements.txt -d wheels
   Get-ChildItem wheels/*.whl | ForEach-Object { "{0}  --hash=sha256:{1}" -f $_.Name, (Get-FileHash $_ -Algorithm SHA256).Hash.ToLower() }
   ```
   and update `build/requirements-win-x64.txt`.
3. If the engine moves to another Python version, update all four fields in `build/python.lock.json` from python.org's release page.
4. Build, test PS5 and Xbox flows end to end, then release.

## Signing

Unsigned builds work, but Windows SmartScreen warns about them until they've
built a reputation. To sign:

- **Free for open source:** apply to [SignPath Foundation](https://signpath.org).
- **Paid:** Azure Trusted Signing or an OV/EV code-signing certificate.

For a PFX certificate, add the repository secrets `SIGNING_CERT_PFX_BASE64`
and `SIGNING_CERT_PASSWORD` (in a protected `release` environment). The release
workflow then signs `LeonidaEditor.exe` and the installer.

## Releasing

1. Update `<Version>` in `Directory.Build.props` and the top of `CHANGELOG.md`; commit to `main`.
2. Wait for the **Build** check on `main` to pass.
3. Start the release: **Actions → Release → Run workflow**, type the version (`0.2.0`). Publishing the draft creates the tag; pushing a tag yourself does nothing.
4. The workflow builds, signs (if set up), attests (public repositories only) and creates a **draft** release with the tag.
5. Test the draft's installer on a clean Windows PC, go through the checklist in [LEGAL.md](LEGAL.md), section 9, then publish.

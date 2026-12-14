# Contributing

Thanks for helping. A few things keep Leonida Editor easy to trust and easy to review.

## Before you start

- For anything bigger than a small fix, open an issue first so we can agree on the approach.
- Save-format work (new edits, game data, transfer code) belongs in the
  [Save Garage engine](https://github.com/NotHGM/save-garage). Leonida Editor only
  updates its submodule to pick those changes up.

## Building and testing

```powershell
git submodule update --init --recursive
dotnet test tests/LeonidaEditor.Core.Tests
pwsh build/build.ps1
```

The core library (`src/LeonidaEditor.Core`) has no Windows dependencies, so its
tests also run on Linux and macOS.

## Rules for changes

- **Security:** don't loosen the engine's loopback, port or token rules, the
  the list of web sites the app may open (`ExternalLinks`) without saying why in
  the pull request. Don't add network calls from the app itself.
- **Dependencies:** add a package only when it's clearly worth it. Versions go
  in `Directory.Packages.props`, pinned to an exact version.
- **UI:** follow [docs/DESIGN.md](docs/DESIGN.md): the system Fluent theme,
  the Windows type ramp, sentence case, buttons named for what they do, and
  errors that say how to fix the problem.
- **Code:** the build treats warnings as errors. Run `dotnet format` before
  you push.

## Legal notices

Don't remove or reword the Save Garage attribution or the "modified version" statement in the README,
NOTICE.md or Settings → Legal: the engine's licence requires them. See [docs/LEGAL.md](docs/LEGAL.md).

## Licence

By contributing you agree your work is released under GPL-3.0-or-later, the
licence of this project.

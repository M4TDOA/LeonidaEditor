# Security policy

## Reporting a problem

Please don't open a public issue for a security problem. Use GitHub's
**private vulnerability reporting** on this repository (Security tab >
Report a vulnerability). Include what you found, how to reproduce it, and
which version you used. You'll get an answer within a week.

Problems in the save engine itself belong to Save Garage: report those as its
[SECURITY.md](https://github.com/NotHGM/save-garage/blob/main/SECURITY.md) describes.

## Supported versions

Only the latest release gets fixes.

## Scams

Leonida Editor will never ask you to paste a PowerShell command, run a script,
turn off your antivirus or share your PSN or Microsoft password. Releases come
only from this repository's Releases page, with SHA-256 sums and a GitHub build
attestation. Anyone offering "Leonida Editor" elsewhere is not us.

## For maintainers

- Keep `.github/workflows` permissions at the minimum; only `release.yml` may write.
- Third-party actions are pinned to full commit SHAs; Dependabot opens pull requests to update them. Review those before merging.
- Turn on: private vulnerability reporting, secret scanning with push protection, Dependabot alerts, and branch protection on `main` requiring the Build and CodeQL checks.
- Review every engine submodule update. The engine handles users' saves and talks to GarlicSaves and Xbox cloud storage.
- Never commit anything from `%LOCALAPPDATA%\LeonidaEditor` or `%LOCALAPPDATA%\SaveGarage`. Those folders hold sign-ins, cookies, Xbox account IDs and keys. `.gitignore` blocks the usual paths.

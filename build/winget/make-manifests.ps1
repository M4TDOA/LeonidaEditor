<#
.SYNOPSIS
    Writes the three winget manifest files for a release (version, installer, en-US locale).

.DESCRIPTION
    The release workflow runs this after the build and attaches winget-manifests-<version>.zip
    to the release. To publish on winget (free): fork microsoft/winget-pkgs, copy the three
    files to manifests/m/M4TDOA/LeonidaEditor/<version>/, and open a pull request. After the
    first one is accepted, people can run: winget install M4TDOA.LeonidaEditor
#>
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Installer,
    [string] $OutDir = 'out/winget'
)
$ErrorActionPreference = 'Stop'
$id = 'M4TDOA.LeonidaEditor'
$name = Split-Path $Installer -Leaf
$sha = (Get-FileHash -Algorithm SHA256 -LiteralPath $Installer).Hash
$url = "https://github.com/M4TDOA/LeonidaEditor/releases/download/v$Version/$name"
$dir = Join-Path $OutDir $Version
New-Item -ItemType Directory -Force $dir | Out-Null
$schema = '1.9.0'

@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.version.$schema.schema.json
PackageIdentifier: $id
PackageVersion: $Version
DefaultLocale: en-US
ManifestType: version
ManifestVersion: $schema
"@ | Set-Content -Encoding utf8 (Join-Path $dir "$id.yaml")

@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.installer.$schema.schema.json
PackageIdentifier: $id
PackageVersion: $Version
InstallerType: inno
Scope: user
InstallModes:
  - interactive
  - silent
UpgradeBehavior: install
Installers:
  - Architecture: x64
    InstallerUrl: $url
    InstallerSha256: $sha
ManifestType: installer
ManifestVersion: $schema
"@ | Set-Content -Encoding utf8 (Join-Path $dir "$id.installer.yaml")

@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.defaultLocale.$schema.schema.json
PackageIdentifier: $id
PackageVersion: $Version
PackageLocale: en-US
Publisher: M4TDOA
PublisherUrl: https://github.com/M4TDOA
PackageName: Leonida Editor
PackageUrl: https://github.com/M4TDOA/LeonidaEditor
License: GPL-3.0
LicenseUrl: https://github.com/M4TDOA/LeonidaEditor/blob/main/LICENSE
ShortDescription: GTA VI story-mode save editor for PS5 and Xbox Series X|S.
Description: Download your GTA VI story saves from a PS5 or from Xbox cloud storage, edit money, weapons, vehicles, cheats and progress, and send them back. Fan-made; not affiliated with Rockstar Games.
Tags:
  - gta6
  - save-editor
  - ps5
  - xbox
ReleaseNotesUrl: https://github.com/M4TDOA/LeonidaEditor/releases/tag/v$Version
ManifestType: defaultLocale
ManifestVersion: $schema
"@ | Set-Content -Encoding utf8 (Join-Path $dir "$id.locale.en-US.yaml")

Compress-Archive -Path "$dir/*" -DestinationPath (Join-Path 'out/dist' "winget-manifests-$Version.zip") -Force
Write-Host "winget manifests for $Version written to $dir"

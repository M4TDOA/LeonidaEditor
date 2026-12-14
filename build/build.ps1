#Requires -Version 7.2
<#
.SYNOPSIS
    Builds Leonida Editor for Windows x64: the app, the bundled engine and Python,
    a portable zip, an installer (if Inno Setup is installed) and SHA256SUMS.txt.

.EXAMPLE
    pwsh build/build.ps1
    pwsh build/build.ps1 -Version 0.2.0 -SkipTests
#>
[CmdletBinding()]
param(
    [string] $Version = '',
    [string] $Configuration = 'Release',
    [switch] $SkipTests,
    [switch] $SkipInstaller,
    # Authenticode-sign LeonidaEditor.exe and the installer (needs SIGNING_CERT_PFX_BASE64
    # and SIGNING_CERT_PASSWORD in the environment; see build/sign.ps1).
    [switch] $Sign
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$Root    = Split-Path -Parent $PSScriptRoot
$Cache   = Join-Path $PSScriptRoot 'cache'
$Out     = Join-Path $Root 'out'
$Publish = Join-Path $Out 'LeonidaEditor'
$Rid     = 'win-x64'

function Step([string] $text) { Write-Host "`n== $text" -ForegroundColor Cyan }

function Assert-Hash([string] $path, [string] $expected) {
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant()
    if ($actual -ne $expected.ToLowerInvariant()) {
        Remove-Item -LiteralPath $path -Force
        throw "SHA-256 mismatch for $(Split-Path -Leaf $path).`n  expected $expected`n  got      $actual`nThe file was deleted. Don't bypass this check."
    }
}

if (-not $Version) {
    [xml] $props = Get-Content (Join-Path $Root 'Directory.Build.props')
    $Version = $props.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
}
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must look like 1.2.3, got '$Version'." }

# ---------------------------------------------------------------- engine
Step 'Checking the engine submodule'
$EngineSrc = Join-Path $Root 'engine'
if (-not (Test-Path (Join-Path $EngineSrc 'engine/main.py'))) {
    throw "The engine is missing. Run: git submodule update --init --recursive"
}
$engineCommit = (git -C $EngineSrc rev-parse HEAD).Trim()
$engineVersion = (Select-String -Path (Join-Path $EngineSrc 'engine/app.py') -Pattern "^VERSION = '([0-9.]+)'").Matches[0].Groups[1].Value
Write-Host "Save Garage engine $engineVersion ($engineCommit)"

# ---------------------------------------------------------------- tests
if (-not $SkipTests) {
    Step 'Running tests'
    dotnet test (Join-Path $Root 'tests/LeonidaEditor.Core.Tests') -c $Configuration
    if ($LASTEXITCODE) { throw 'Tests failed.' }
}

# ---------------------------------------------------------------- app
Step "Publishing Leonida Editor $Version ($Rid, self-contained)"
if (Test-Path $Out) { Remove-Item $Out -Recurse -Force }
dotnet publish (Join-Path $Root 'src/LeonidaEditor/LeonidaEditor.csproj') `
    -c $Configuration -r $Rid --self-contained true `
    -p:PublishReadyToRun=true -p:Version=$Version -o $Publish
if ($LASTEXITCODE) { throw 'dotnet publish failed.' }

# ---------------------------------------------------------------- engine files
Step 'Copying the engine'
$EngineDst = Join-Path $Publish 'engine'
New-Item -ItemType Directory -Force $EngineDst | Out-Null
foreach ($item in 'engine', 'vendor', 'LICENSE', 'NOTICE', 'CREDITS.md', 'README.md', 'requirements.txt') {
    Copy-Item -Recurse -Force (Join-Path $EngineSrc $item) $EngineDst
}
# Leonida Editor has its own screens: the engine's web page isn't shipped, and with it no game artwork. The
# engine still reads two data files from its ui folder (teleport places and ground heights), so only those go in.
foreach ($data in 'ui/map/places.json', 'ui/map/ground.bin.gz') {
    $from = Join-Path $EngineSrc $data
    if (-not (Test-Path $from)) { throw "The engine no longer has $data. Check what it reads from its ui folder." }
    $to = Join-Path $EngineDst $data
    New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
    Copy-Item -Recurse -Force $from $to
}
Get-ChildItem $EngineDst -Recurse -Directory -Filter '__pycache__' | Remove-Item -Recurse -Force
# Official Save Garage builds carry a relay token; forks must not. Make sure none slipped in.
if (Test-Path (Join-Path $EngineDst 'relay.token')) { throw 'relay.token must not be shipped in Leonida Editor builds.' }

# The PS5's Data Transfer screen shows the sender's name: Leonida Editor, not the engine's own.
Step 'Naming the PS5 transfer'
python (Join-Path $Root 'tools/brand_engine.py') $EngineDst
if ($LASTEXITCODE) { throw 'Naming the PS5 transfer failed (see the message above).' }

# ---------------------------------------------------------------- Python
Step 'Adding Python'
$lock = Get-Content (Join-Path $PSScriptRoot 'python.lock.json') -Raw | ConvertFrom-Json
if (-not $lock.sha256) { throw 'build/python.lock.json has no sha256. See the note in that file.' }
New-Item -ItemType Directory -Force $Cache | Out-Null
$zip = Join-Path $Cache $lock.file
if (-not (Test-Path $zip)) {
    Write-Host "Downloading $($lock.url)"
    Invoke-WebRequest -Uri $lock.url -OutFile $zip -UseBasicParsing
}
Assert-Hash $zip $lock.sha256

$PyDir = Join-Path $Publish 'python'
Expand-Archive -LiteralPath $zip -DestinationPath $PyDir -Force

$signature = Get-AuthenticodeSignature (Join-Path $PyDir 'python.exe')
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Python Software Foundation') {
    throw "python.exe isn't validly signed by the Python Software Foundation ($($signature.Status))."
}

# Let the embeddable Python find the packages installed next to it.
$pth = Get-ChildItem $PyDir -Filter 'python3*._pth' | Select-Object -First 1
Add-Content -LiteralPath $pth.FullName -Value 'Lib\site-packages' -Encoding ascii

$site = Join-Path $PyDir 'Lib/site-packages'
$pyTag = ($lock.version -split '\.')[0..1] -join ''
python -m pip install --disable-pip-version-check --no-deps --no-compile `
    --only-binary=:all: --platform win_amd64 --implementation cp --python-version $pyTag `
    --require-hashes -r (Join-Path $PSScriptRoot 'requirements-win-x64.txt') --target $site
if ($LASTEXITCODE) { throw 'Installing the engine packages failed (a hash mismatch stops it on purpose).' }

# ---------------------------------------------------------------- notices
Step 'Writing notices'
Copy-Item (Join-Path $Root 'LICENSE') (Join-Path $Publish 'LICENSE.txt')
Copy-Item (Join-Path $Root 'NOTICE.md') (Join-Path $Publish 'NOTICE.md')
@{
    leonidaEditor = $Version
    engine = $engineVersion
    engineCommit = $engineCommit
    python = $lock.version
    built = (Get-Date).ToUniversalTime().ToString('o')
} | ConvertTo-Json | Set-Content (Join-Path $Publish 'versions.json') -Encoding utf8

if ($Sign) {
    Step 'Signing LeonidaEditor.exe'
    & (Join-Path $PSScriptRoot 'sign.ps1') -Files (Join-Path $Publish 'LeonidaEditor.exe')
}

# ---------------------------------------------------------------- packages
Step 'Packaging'
$Dist = Join-Path $Out 'dist'
New-Item -ItemType Directory -Force $Dist | Out-Null
$portable = Join-Path $Dist "LeonidaEditor-$Version-windows-x64-portable.zip"
Compress-Archive -Path $Publish -DestinationPath $portable -CompressionLevel Optimal

$iscc = Get-Command iscc.exe -ErrorAction SilentlyContinue
if (-not $iscc) {
    $default = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'
    if (Test-Path $default) { $iscc = Get-Item $default }
}
if ($SkipInstaller) {
    Write-Host 'Installer skipped.'
} elseif ($iscc) {
    & $iscc.Source "/DAppVersion=$Version" "/DSourceDir=$Publish" "/DOutputDir=$Dist" (Join-Path $PSScriptRoot 'installer/LeonidaEditor.iss')
    if ($LASTEXITCODE) { throw 'Inno Setup failed.' }
    if ($Sign) {
        Step 'Signing the installer'
        & (Join-Path $PSScriptRoot 'sign.ps1') -Files (Get-ChildItem $Dist -Filter '*-setup.exe').FullName
    }
} else {
    Write-Warning 'Inno Setup 6 not found, so no installer was made. Install it with: winget install JRSoftware.InnoSetup'
}

$packages = @(Get-ChildItem -LiteralPath $Dist -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object Name)
if ($packages.Count -eq 0) { throw "No packages were built in $Dist." }
$sums = foreach ($file in $packages) {
    '{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -LiteralPath $file.FullName).Hash.ToLowerInvariant(), $file.Name
}
Set-Content -LiteralPath (Join-Path $Dist 'SHA256SUMS.txt') -Value $sums -Encoding ascii
if (-not (Test-Path (Join-Path $Dist 'SHA256SUMS.txt'))) { throw 'SHA256SUMS.txt was not written.' }

Step 'Done'
Get-ChildItem $Dist | Format-Table Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } -AutoSize

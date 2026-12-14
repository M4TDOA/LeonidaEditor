#Requires -Version 7.2
<#
.SYNOPSIS
    Authenticode-signs files with a code-signing certificate given as a
    base64 PFX in SIGNING_CERT_PFX_BASE64 and its password in SIGNING_CERT_PASSWORD.

.NOTES
    The certificate is written to a temporary file only for signtool and
    deleted straight after. For open-source projects, SignPath Foundation and
    Azure Trusted Signing are alternatives that keep the key off the runner.
#>
[CmdletBinding()]
param([Parameter(Mandatory)] [string[]] $Files)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not $env:SIGNING_CERT_PFX_BASE64 -or -not $env:SIGNING_CERT_PASSWORD) {
    throw 'SIGNING_CERT_PFX_BASE64 and SIGNING_CERT_PASSWORD must be set to sign.'
}

$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1
if (-not $signtool) { throw 'signtool.exe not found. Install the Windows SDK.' }

$pfx = Join-Path ([IO.Path]::GetTempPath()) ("sign-" + [guid]::NewGuid() + '.pfx')
try {
    [IO.File]::WriteAllBytes($pfx, [Convert]::FromBase64String($env:SIGNING_CERT_PFX_BASE64))
    foreach ($file in $Files) {
        & $signtool.FullName sign /fd SHA256 /td SHA256 /tr 'http://timestamp.digicert.com' `
            /f $pfx /p $env:SIGNING_CERT_PASSWORD /d 'Leonida Editor' $file
        if ($LASTEXITCODE) { throw "Signing $file failed." }
        & $signtool.FullName verify /pa $file
        if ($LASTEXITCODE) { throw "Signature check of $file failed." }
    }
} finally {
    Remove-Item -LiteralPath $pfx -Force -ErrorAction SilentlyContinue
}

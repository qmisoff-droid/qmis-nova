#Requires -Version 7.0
[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows -or $env:GITHUB_ACTIONS -ne 'true' -or $env:NOVA_RUNNER_TYPE -ne 'github-hosted') {
    throw 'Only run on an ephemeral GitHub-hosted Windows runner.'
}
$root = Split-Path -Parent $PSScriptRoot
$setup = Join-Path $root 'artifacts/release/NOVA-1.0.0-rc.1-Setup-x64.exe'
$destination = Join-Path $env:RUNNER_TEMP ("NOVA installation " + [guid]::NewGuid().ToString('N'))
$uninstall = Join-Path $destination 'unins000.exe'
$program = Join-Path $destination 'NovaOS.App.exe'
if (Test-Path -LiteralPath $destination) { throw 'Target must be empty' }
if ((Get-FileHash $setup).Hash -ne (Get-Content "$setup.sha256" -Raw).Split(' ')[0]) { throw 'Digest mismatch' }
$flags = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
$install = Start-Process -FilePath $setup -ArgumentList "$flags /DIR=`"$destination`"" -PassThru -Wait
if ($install.ExitCode -ne 0) { throw "Setup failed $($install.ExitCode)" }
try {
    if (-not (Test-Path -LiteralPath $uninstall -PathType Leaf)) { throw 'Uninstaller missing' }
    $source = Join-Path $root 'artifacts/app'
    $files = Get-ChildItem -LiteralPath $source -File -Recurse -Force
    foreach ($file in $files) {
        $relative = [IO.Path]::GetRelativePath($source,$file.FullName)
        $copy = Join-Path $destination $relative
        if ((Get-FileHash -LiteralPath $copy).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) {
            throw "Installation mismatch: $relative"
        }
    }
    Write-Output "Installed files verified: $($files.Count)"
    & (Join-Path $PSScriptRoot 'smoke.ps1') -AppFolder $destination
}
finally {
    if (Test-Path -LiteralPath $uninstall) {
        $remove = Start-Process -FilePath $uninstall -ArgumentList $flags -Wait -PassThru
        if ($remove.ExitCode -ne 0) { throw "Uninstall failed $($remove.ExitCode)" }
    }
}
if (Test-Path -LiteralPath $program) { throw 'Installed EXE remains' }
Write-Output 'Installation, installed startup and uninstall verified'

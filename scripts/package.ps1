#Requires -Version 7.0
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'artifacts/app'
$destination = Join-Path $root 'artifacts/release'
$archive = Join-Path $destination 'NOVA-0.1.0-rc.1-win-x64.zip'
$checksum = "$archive.sha256"

foreach ($file in @('NovaOS.App.exe', 'NovaOS.App.pri', 'App.xbf', 'MainWindow.xbf',
    'NovaOS.Core.dll', 'NovaOS.Infrastructure.dll', 'NovaOS.Presentation.dll',
    'ru/NovaOS.Presentation.resources.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $source $file) -PathType Leaf)) {
        throw "Cannot package: missing $file."
    }
}
if (Test-Path -LiteralPath (Join-Path $source 'NovaOS.Privileged.dll')) {
    throw 'The RC must not include the privileged project.'
}

New-Item -ItemType Directory -Path $destination -Force | Out-Null
if (Test-Path -LiteralPath $archive) { Remove-Item -LiteralPath $archive }
if (Test-Path -LiteralPath $checksum) { Remove-Item -LiteralPath $checksum }
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $source, $archive, [System.IO.Compression.CompressionLevel]::Optimal, $false)

# Verify that every published file is present in the archive with the same length.
$zip = [System.IO.Compression.ZipFile]::OpenRead($archive)
try {
    foreach ($file in Get-ChildItem -LiteralPath $source -Recurse -Force -File) {
        $relative = [IO.Path]::GetRelativePath($source, $file.FullName).Replace('\', '/')
        $entry = $zip.GetEntry($relative)
        if ($null -eq $entry -or $entry.Length -ne $file.Length) {
            throw "Archive is missing or has truncated file: $relative"
        }
    }
}
finally {
    $zip.Dispose()
}

$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($archive))" | Set-Content -LiteralPath $checksum -Encoding ascii
Write-Output "RC archive: $archive"
Write-Output "SHA-256: $hash"

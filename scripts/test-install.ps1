#Requires -Version 7.0
[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows -or $env:GITHUB_ACTIONS -ne 'true' -or $env:NOVA_RUNNER_TYPE -ne 'github-hosted') {
    throw 'Only run on an ephemeral GitHub-hosted Windows runner.'
}
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
if (-not (Test-Path $compiler)) { $compiler = (Get-Command ISCC.exe -ErrorAction Stop).Source }
& $compiler /Q /DIsolated (Join-Path $PSScriptRoot 'setup.iss')
if ($LASTEXITCODE -ne 0) { throw 'Validation setup failed' }
$setup = Join-Path $root 'artifacts/validation/NOVA-1.0.0-rc.1-Setup-x64.exe'
$destination = Join-Path $env:RUNNER_TEMP ("NOVA проверка " + [guid]::NewGuid().ToString('N'))
$uninstall = Join-Path $destination 'unins000.exe'
$program = Join-Path $destination 'NovaOS.App.exe'
$link = Join-Path $destination 'Test Desktop\NOVA OS Toolkit.lnk'
if (Test-Path -LiteralPath $destination) { throw 'Target must be empty' }
$shell = New-Object -ComObject WScript.Shell
foreach ($mode in @('default','opt-out','reinstall')) {
$flags = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
if ($mode -eq 'opt-out') { $flags += ' /MERGETASKS="!desktopicon"' }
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
    if ((Test-Path -LiteralPath $link) -ne ($mode -ne 'opt-out')) { throw "Shortcut selection failed $mode" }
    if ($mode -ne 'opt-out') {
        $shortcut = $shell.CreateShortcut($link)
        if ($shortcut.TargetPath -ne $program -or $shortcut.WorkingDirectory.TrimEnd('\') -ne $destination -or
            ($shortcut.IconLocation -split ',')[0].Trim('"') -ne (Join-Path $destination 'Assets\Nova.ico') -or $shortcut.Arguments) { throw "Invalid link $($shortcut.IconLocation)" }
        Write-Output "Shortcut verified $mode $($shortcut.TargetPath)"
    }
    & (Join-Path $PSScriptRoot 'smoke.ps1') -AppFolder $destination
}
finally {
    if (Test-Path -LiteralPath $uninstall) {
        $remove = Start-Process -FilePath $uninstall -ArgumentList $flags -Wait -PassThru
        if ($remove.ExitCode -ne 0) { throw "Uninstall failed $($remove.ExitCode)" }
    }
}
if (Test-Path -LiteralPath $link) { throw 'Shortcut remains' }
if (Test-Path -LiteralPath $program) { throw 'Installed EXE remains' }
Write-Output 'Installation, installed startup and uninstall verified'
}

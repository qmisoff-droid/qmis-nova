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
$setup = Join-Path $root 'artifacts/validation/NOVA-1.0.0-rc.2-Setup-x64.exe'
$destination = Join-Path $env:RUNNER_TEMP ("NOVA проверка " + [guid]::NewGuid().ToString('N'))
$uninstall = Join-Path $destination 'unins000.exe'
$program = Join-Path $destination 'NovaOS.App.exe'
$link = Join-Path $destination 'Test Desktop\NOVA OS Toolkit.lnk'
if (Test-Path -LiteralPath $destination) { throw 'Target must be empty' }
# The WScript.Shell automation wrapper may lose Unicode paths. Read the actual .lnk via IShellLinkW.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
[ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellLinkW {
    void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, IntPtr find, uint flags);
    void GetIDList(); void SetIDList(); void GetDescription(); void SetDescription();
    void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length);
    void SetWorkingDirectory();
    void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int length);
    void SetArguments(); void GetHotkey(); void SetHotkey(); void GetShowCmd(); void SetShowCmd();
    void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, out int index);
}
public static class NovaLink {
    public static string[] Read(string filename) {
        var obj=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
        try {
            ((IPersistFile)obj).Load(filename,0);
            var link=(IShellLinkW)obj;
            var target=new StringBuilder(2048);
            var folder=new StringBuilder(2048);
            var icon=new StringBuilder(2048);
            var args=new StringBuilder(2048);
            int index;
            link.GetPath(target,2048,IntPtr.Zero,0);
            link.GetWorkingDirectory(folder,2048);
            link.GetIconLocation(icon,2048,out index);
            link.GetArguments(args,2048);
            return new[]{target.ToString(),folder.ToString(),icon.ToString(),index.ToString(),args.ToString()};
        } finally { Marshal.ReleaseComObject(obj); }
    }
}
'@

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
        $target,$working,$icon,$index,$arguments = [NovaLink]::Read($link)
        Write-Output "Shell link: $target | $working | $icon | $index"
        if ($target -ne $program) { throw 'Target path mismatch' }
        if ($working.TrimEnd('\') -ne $destination) { throw 'Working directory mismatch' }
        if ($icon -ne (Join-Path $destination 'Assets\Nova.ico') -or $index -ne '0') { throw 'ICO mismatch' }
        if ($arguments) { throw 'Unexpected arguments' }
        Write-Output "Shortcut verified $mode $target"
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

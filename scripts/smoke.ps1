#Requires -Version 7.0
[CmdletBinding()]
param([string]$AppFolder = (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts/app'))

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'WinUI startup requires Windows.' }

$folder = $AppFolder
$start = [System.Diagnostics.ProcessStartInfo]::new((Join-Path $folder 'NovaOS.App.exe'))
$start.UseShellExecute = $false
$start.WorkingDirectory = $folder
$start.ArgumentList.Add('--smoke-test')
$start.RedirectStandardOutput = $true
$process = [System.Diagnostics.Process]::Start($start)
try {
    $output = $process.StandardOutput.ReadToEndAsync()
    if (-not $process.WaitForExit(60000)) {
        $process.Kill()
        throw 'The window did not finish its startup check within 60 seconds.'
    }
    $trace = $output.GetAwaiter().GetResult()
    Write-Output $trace
    if ($process.ExitCode -ne 0 -or $trace -notmatch 'NOVA startup: verified') {
        Get-ChildItem -LiteralPath $folder -File |
            Where-Object { $_.Extension -in '.pri', '.xbf' -or $_.Name -eq 'Microsoft.UI.Xaml.dll' } |
            Select-Object Name, Length | Out-Host
        throw "WinUI startup or component check failed with code $($process.ExitCode)."
    }
    Write-Output 'WinUI window loaded and NOVA libraries were readable.'
}
finally {
    $process.Dispose()
}

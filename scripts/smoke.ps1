#Requires -Version 7.0
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'WinUI startup requires Windows.' }

$folder = Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts/app'
$exe = Join-Path $folder 'NovaOS.App.exe'
$process = Start-Process -FilePath $exe -WorkingDirectory $folder -ArgumentList '--smoke-test' -PassThru
try {
    if (-not $process.WaitForExit(60000)) {
        $process.Kill()
        throw 'The window did not finish its startup check within 60 seconds.'
    }
    if ($process.ExitCode -ne 0) {
        throw "WinUI startup or component check failed with code $($process.ExitCode)."
    }
    Write-Output 'WinUI window loaded and NOVA libraries were readable.'
}
finally {
    $process.Dispose()
}

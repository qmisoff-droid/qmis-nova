#Requires -Version 7.0
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) {
    throw 'The WinUI XAML compiler requires Windows. Use dotnet test tests/NovaOS.Tests for portable tests.'
}

function Invoke-NovaDotNet {
    param([string[]]$Arguments)
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE."
    }
}

Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $platform = '-p:Platform=x64'
    $release = @('-c', 'Release', $platform)
    Invoke-NovaDotNet -Arguments @('restore', 'NOVA.sln', $platform)
    Invoke-NovaDotNet -Arguments (@('build', 'NOVA.sln', '--no-restore') + $release)
    Invoke-NovaDotNet -Arguments (@('test', 'tests/NovaOS.Tests/NovaOS.Tests.csproj',
        '--no-build', '--logger', 'trx;LogFileName=tests.trx',
        '--results-directory', 'artifacts/tests') + $release)

    [xml]$results = Get-Content -Raw -LiteralPath 'artifacts/tests/tests.trx'
    if ([int]$results.TestRun.ResultSummary.Counters.executed -lt 1) {
        throw 'No tests ran.'
    }

    Invoke-NovaDotNet -Arguments (@('publish', 'src/NovaOS.App/NovaOS.App.csproj',
        '--no-build', '-o', 'artifacts/app') + $release)
    foreach ($file in @('NovaOS.App.exe', 'Assets/Nova.ico', 'Assets/Nova.png', 'NovaOS.App.dll', 'NovaOS.App.pri', 'App.xbf', 'MainWindow.xbf',
        'NovaOS.Core.dll',
        'NovaOS.Infrastructure.dll', 'NovaOS.Presentation.dll', 'ru/NovaOS.Presentation.resources.dll')) {
        if (-not (Test-Path -LiteralPath "artifacts/app/$file" -PathType Leaf)) {
            throw "Publication is missing $file."
        }
    }
    if (Test-Path -LiteralPath 'artifacts/app/NovaOS.Privileged.dll') {
        throw 'The UI package must not include the privileged project.'
    }
}
finally {
    Pop-Location
}

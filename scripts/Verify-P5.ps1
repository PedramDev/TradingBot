param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P4.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P4 regression verification failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~GapImbalanceAnalyzerTests'
    if ($LASTEXITCODE -ne 0) { throw 'P5 focused unit tests failed.' }
}
finally {
    Pop-Location
}

param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P2.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P2 regression verification failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~SupplyDemandZoneAnalyzerTests'
    if ($LASTEXITCODE -ne 0) { throw 'P3 focused unit tests failed.' }
}
finally {
    Pop-Location
}

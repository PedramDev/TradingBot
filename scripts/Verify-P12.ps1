param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P11.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P11 regression verification failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~TradingBot.UnitTests.Strategy.Setup'
    if ($LASTEXITCODE -ne 0) { throw 'P12 focused unit tests failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~SupplyDemandZoneAnalyzerTests.Analyze_RetainsExactReadOnlyCanonicalSourceSequence|FullyQualifiedName~SupplyDemandZoneAnalyzerTests.Analyze_ZeroZoneAndEmptyResultsStillRetainCanonicalSourceSequence'
    if ($LASTEXITCODE -ne 0) { throw 'P3 source-provenance regression tests failed.' }
}
finally {
    Pop-Location
}

param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P3.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P3 regression verification failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~ZoneFreshnessAnalyzerTests'
    if ($LASTEXITCODE -ne 0) { throw 'P4 focused unit tests failed.' }

    dotnet test tests/TradingBot.IntegrationTests/TradingBot.IntegrationTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~ZoneFreshnessPersistenceTests'
    if ($LASTEXITCODE -ne 0) { throw 'P4 focused integration tests failed.' }
}
finally {
    Pop-Location
}

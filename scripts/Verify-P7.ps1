param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P6.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P6 regression verification failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~MarketRegime'
    if ($LASTEXITCODE -ne 0) { throw 'P7 focused unit tests failed.' }
}
finally {
    Pop-Location
}

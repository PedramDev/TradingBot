param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P12.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P12 regression verification failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~TradingBot.UnitTests.Strategy.P13'
    if ($LASTEXITCODE -ne 0) { throw 'P13 focused unit tests failed.' }
}
finally {
    Pop-Location
}

param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P13.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P13 regression verification failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~TradingBot.UnitTests.Strategy.P14'
    if ($LASTEXITCODE -ne 0) { throw 'P14 focused unit tests failed.' }
}
finally {
    Pop-Location
}

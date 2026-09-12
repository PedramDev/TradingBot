param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P8.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P8 regression verification failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~ZoneReaction'
    if ($LASTEXITCODE -ne 0) { throw 'P9 focused unit tests failed.' }
}
finally {
    Pop-Location
}

param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P10.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P10 regression verification failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~MultiTimeframeContext'
    if ($LASTEXITCODE -ne 0) { throw 'P11 focused unit tests failed.' }
}
finally {
    Pop-Location
}

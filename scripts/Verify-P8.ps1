param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P7.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P7 regression verification failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj `
        --configuration Release `
        --no-build `
        --filter 'FullyQualifiedName~SpikeDisplacement'
    if ($LASTEXITCODE -ne 0) { throw 'P8 focused unit tests failed.' }
}
finally {
    Pop-Location
}

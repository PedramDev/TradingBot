param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P0.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P0 regression verification failed.' }

    dotnet format TradingBot.sln --verify-no-changes --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Formatting verification failed.' }

    dotnet ef migrations has-pending-model-changes `
        --project src/TradingBot.Infrastructure/TradingBot.Infrastructure.csproj `
        --startup-project src/TradingBot.Infrastructure/TradingBot.Infrastructure.csproj `
        --context TradingBotDbContext `
        --configuration Release `
        --no-build
    if ($LASTEXITCODE -ne 0) { throw 'EF model validation failed.' }

    dotnet list TradingBot.sln package --vulnerable --include-transitive
    if ($LASTEXITCODE -ne 0) { throw 'Package vulnerability check failed.' }

    git diff --check
    if ($LASTEXITCODE -ne 0) { throw 'Git whitespace validation failed.' }
}
finally {
    Pop-Location
}

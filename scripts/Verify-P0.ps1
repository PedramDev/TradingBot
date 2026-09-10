param(
    [switch]$UnitOnly
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed.' }

    dotnet restore TradingBot.sln
    if ($LASTEXITCODE -ne 0) { throw 'dotnet restore failed.' }

    dotnet build TradingBot.sln --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed.' }

    dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj --configuration Release --no-build --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed.' }

    if (-not $UnitOnly) {
        if ([string]::IsNullOrWhiteSpace($env:ConnectionStrings__TestAdmin)) {
            $userOverride =
                [Environment]::GetEnvironmentVariable('ConnectionStrings__TestAdmin', 'User')
            if (-not [string]::IsNullOrWhiteSpace($userOverride)) {
                $env:ConnectionStrings__TestAdmin = $userOverride
            }
        }

        if ([string]::IsNullOrWhiteSpace($env:ConnectionStrings__TestAdmin)) {
            throw 'ConnectionStrings__TestAdmin is not configured for integration tests.'
        }

        if ($env:ConnectionStrings__TestAdmin -notmatch '(?i)(?:^|;)\s*Password\s*=\s*[^;\s]') {
            throw 'ConnectionStrings__TestAdmin must contain a non-empty Password for the local SCRAM-authenticated PostgreSQL service.'
        }

        dotnet test tests/TradingBot.IntegrationTests/TradingBot.IntegrationTests.csproj --configuration Release --no-build --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Integration tests failed.' }
    }
}
finally {
    Pop-Location
}

param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    & (Join-Path $PSScriptRoot 'Verify-P1.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'P1 regression verification failed.' }
}
finally {
    Pop-Location
}

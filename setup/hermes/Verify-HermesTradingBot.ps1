[CmdletBinding()]
param(
    [string]$ProfileName = "tradingbot",
    [string]$ProjectPath = (Get-Location).Path
)

$ErrorActionPreference = "Continue"
$ProjectPath = (Resolve-Path $ProjectPath).Path

Write-Host "Hermes TradingBot verification" -ForegroundColor Cyan
Write-Host "Profile: $ProfileName"
Write-Host "Project: $ProjectPath"
Write-Host ""

& hermes --version
Write-Host ""

$keys = @(
    "terminal.backend",
    "terminal.cwd",
    "terminal.timeout",
    "terminal.home_mode",
    "timezone",
    "approvals.mode",
    "approvals.timeout",
    "approvals.denial_breaker_threshold",
    "security.redact_secrets",
    "security.tirith_enabled",
    "security.tirith_fail_open",
    "checkpoints.enabled",
    "checkpoints.max_snapshots",
    "memory.memory_enabled",
    "memory.user_profile_enabled",
    "memory.memory_char_limit",
    "memory.write_approval",
    "skills.write_approval",
    "skills.guard_agent_created",
    "compression.enabled",
    "compression.threshold",
    "compression.target_ratio",
    "compression.tail_mode",
    "compression.protect_last_n",
    "compression.protect_first_n",
    "agent.tool_use_enforcement",
    "agent.execution_guidance",
    "delegation.max_concurrent_children",
    "delegation.max_spawn_depth",
    "delegation.worktree_isolation"
)

foreach ($key in $keys) {
    $value = (& hermes -p $ProfileName config get $key 2>&1 | Out-String).Trim()
    "{0,-42} {1}" -f $key, $value
}

Write-Host ""
Write-Host "Toolsets:" -ForegroundColor Cyan
& hermes -p $ProfileName tools list --platform cli

Write-Host ""
Write-Host "Config check:" -ForegroundColor Cyan
& hermes -p $ProfileName config check

Write-Host ""
Write-Host "Doctor:" -ForegroundColor Cyan
& hermes -p $ProfileName doctor

Write-Host ""
Write-Host "Prompt-size report (offline):" -ForegroundColor Cyan
Push-Location $ProjectPath
try {
    & hermes -p $ProfileName prompt-size
} finally {
    Pop-Location
}

Write-Host ""
Write-Host "Project context:" -ForegroundColor Cyan
$ctx = Join-Path $ProjectPath ".hermes.md"
if (Test-Path $ctx) {
    Write-Host "OK  .hermes.md found" -ForegroundColor Green
} else {
    Write-Host "FAIL .hermes.md not found" -ForegroundColor Red
}

Write-Host ""
Write-Host "Provider/auth status:" -ForegroundColor Cyan
& hermes -p $ProfileName status

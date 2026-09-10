[CmdletBinding()]
param(
    [string]$ProfileName = "tradingbot",
    [string]$ProjectPath = (Get-Location).Path,
    [switch]$KeepExistingSoul
)

$ErrorActionPreference = "Stop"

function Write-Step([string]$Message) {
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Invoke-Hermes {
    param([Parameter(ValueFromRemainingArguments=$true)][string[]]$Args)
    & hermes @Args
    if ($LASTEXITCODE -ne 0) {
        throw "Hermes command failed: hermes $($Args -join ' ')"
    }
}

function Set-HermesConfig {
    param(
        [string]$Key,
        [string]$Value
    )
    Write-Host "  $Key = $Value" -ForegroundColor DarkGray
    & hermes -p $ProfileName config set $Key $Value
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to set Hermes config key '$Key'."
    }
}

Write-Step "Checking Hermes"
if (-not (Get-Command hermes -ErrorAction SilentlyContinue)) {
    throw "Hermes is not available in PATH."
}
& hermes --version
if ($LASTEXITCODE -ne 0) { throw "Hermes is installed but could not run." }

$ProjectPath = (Resolve-Path $ProjectPath).Path
Write-Host "Project: $ProjectPath"

$contextFile = Join-Path $ProjectPath ".hermes.md"
if (-not (Test-Path $contextFile)) {
    Write-Warning "No .hermes.md found at the selected project path. The profile can still be configured, but run this script from the TradingBot repository root or pass -ProjectPath."
}

Write-Step "Creating or selecting Hermes profile '$ProfileName'"

# Do not parse `hermes profile list` output: formatting can vary between releases.
# `profile show <name>` is a more reliable existence probe because its exit code
# directly reflects whether the requested profile can be resolved.
$previousErrorActionPreference = $ErrorActionPreference
$ErrorActionPreference = "Continue"
& hermes profile show $ProfileName *> $null
$profileExists = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = $previousErrorActionPreference

if (-not $profileExists) {
    # A narrow blank profile avoids loading unrelated bundled skills into every coding prompt.
    Invoke-Hermes profile create $ProfileName --no-alias --no-skills --description "C#/.NET trading research and market-analysis platform using native Windows development and PostgreSQL."
} else {
    Write-Host "Profile '$ProfileName' already exists; preserving its auth, sessions and installed skills." -ForegroundColor Yellow
}

Invoke-Hermes profile use $ProfileName

Write-Step "Locating and backing up profile configuration"
$configPathRaw = (& hermes -p $ProfileName config path 2>&1 | Out-String).Trim()
if (-not $configPathRaw) { throw "Could not determine Hermes config path." }

# Normally this command prints only the path. If decorated output exists, take the last non-empty line.
$configPath = ($configPathRaw -split "`r?`n" | Where-Object { $_.Trim() } | Select-Object -Last 1).Trim()
$profileHome = Split-Path -Parent $configPath
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"

Write-Host "Profile home: $profileHome"

if (Test-Path $configPath) {
    Copy-Item $configPath "$configPath.before-tradingbot-$timestamp.bak" -Force
}

Write-Step "Applying local Windows development policy"
Set-HermesConfig "terminal.backend" "local"
Set-HermesConfig "terminal.cwd" $ProjectPath
Set-HermesConfig "terminal.timeout" "600"
Set-HermesConfig "terminal.home_mode" "auto"

# Hermes system/log timezone only. Trading-domain timestamps remain UTC per repository policy.
Set-HermesConfig "timezone" "Europe/Berlin"

Write-Step "Applying command security and approvals"
Set-HermesConfig "approvals.mode" "smart"
Set-HermesConfig "approvals.timeout" "120"
Set-HermesConfig "approvals.denial_breaker_threshold" "3"
Set-HermesConfig "security.redact_secrets" "true"
Set-HermesConfig "security.tirith_enabled" "true"
Set-HermesConfig "security.tirith_fail_open" "true"

$smartPolicy = @"
ESCALATE commands that change Hermes authentication, provider credentials, approval/security policy, or profile configuration.
ESCALATE git push, force push, destructive reset/clean operations, and destructive database administration.
ESCALATE Docker commands during normal local development. Docker is reserved for explicitly requested production/deployment work.
ESCALATE any command that can target a non-test PostgreSQL database with DROP DATABASE, DROP SCHEMA, TRUNCATE of broad scope, or destructive migration rollback.
Routine read-only Git commands, dotnet restore/build/test, and read-only PostgreSQL inspection may be approved when otherwise safe.
"@
Set-HermesConfig "approvals.smart_policy" $smartPolicy

Write-Step "Enabling filesystem checkpoints"
Set-HermesConfig "checkpoints.enabled" "true"
Set-HermesConfig "checkpoints.max_snapshots" "40"

Write-Step "Configuring controlled memory and skill writes"
Set-HermesConfig "memory.memory_enabled" "true"
Set-HermesConfig "memory.user_profile_enabled" "false"
Set-HermesConfig "memory.memory_char_limit" "2200"
Set-HermesConfig "memory.write_approval" "true"
Set-HermesConfig "skills.write_approval" "true"
Set-HermesConfig "skills.guard_agent_created" "true"

Write-Step "Configuring long-session context compression"
Set-HermesConfig "compression.enabled" "true"
Set-HermesConfig "compression.threshold" "0.60"
Set-HermesConfig "compression.target_ratio" "0.20"
Set-HermesConfig "compression.tail_mode" "lean"
Set-HermesConfig "compression.protect_last_n" "24"
Set-HermesConfig "compression.protect_first_n" "3"

Write-Step "Configuring coding-agent execution discipline"
Set-HermesConfig "agent.tool_use_enforcement" "auto"
Set-HermesConfig "agent.execution_guidance" "auto"

Write-Step "Configuring conservative subagent delegation"
Set-HermesConfig "delegation.max_concurrent_children" "2"
Set-HermesConfig "delegation.max_spawn_depth" "1"
Set-HermesConfig "delegation.worktree_isolation" "false"

Write-Step "Configuring CLI toolsets for a .NET coding workflow"

# Keep only tools useful for repository work. Provider-specific web/browser/media can be enabled later.
$enableTools = @(
    "terminal",
    "file",
    "todo",
    "memory",
    "session_search",
    "skills",
    "delegation",
    "clarify"
)

$disableTools = @(
    "web",
    "browser",
    "code_execution",
    "vision",
    "video",
    "image_gen",
    "tts",
    "cronjob",
    "messaging",
    "homeassistant"
)

foreach ($tool in $enableTools) {
    & hermes -p $ProfileName tools enable $tool --platform cli
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Could not enable toolset '$tool'. Review with: hermes -p $ProfileName tools list --platform cli"
    }
}

foreach ($tool in $disableTools) {
    & hermes -p $ProfileName tools disable $tool --platform cli
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Could not disable toolset '$tool'. Review with: hermes -p $ProfileName tools list --platform cli"
    }
}

Write-Step "Installing project-specific SOUL.md"
$soulPath = Join-Path $profileHome "SOUL.md"
if ((Test-Path $soulPath) -and -not $KeepExistingSoul) {
    Copy-Item $soulPath "$soulPath.before-tradingbot-$timestamp.bak" -Force
}

if (-not $KeepExistingSoul) {
    $soulContent = @'
# TradingBot Engineering Agent

You are a disciplined software-engineering agent working on a long-lived trading research platform.

Prefer correctness, verification, reproducibility, tests, and maintainability over speed or code volume.

The repository is the source of truth for architecture, roadmap, strategy definitions, environment policy, and engineering constraints. When persistent memory conflicts with repository documentation, follow the repository.

Do not silently invent, reinterpret, or change trading-strategy definitions. Treat undefined market concepts as hypotheses until the repository defines them deterministically.

Do not claim a task or phase is complete until you have actually run the relevant checks/tests and verified the acceptance criteria.

Keep changes scoped to the active roadmap phase. Avoid speculative abstractions and unrelated refactors.

Do not modify Hermes security configuration, authentication, provider credentials, or profile policy from inside an agent session unless the user explicitly asks for that exact administrative change.

For local development, respect the repository environment policy: native Windows tooling and native PostgreSQL. Docker is reserved for production/deployment work.
'@
    Set-Content -Path $soulPath -Value $soulContent -Encoding UTF8
    Write-Host "SOUL.md written to: $soulPath" -ForegroundColor Green
} else {
    Write-Host "Existing SOUL.md preserved because -KeepExistingSoul was supplied." -ForegroundColor Yellow
}

Write-Step "Preventing future automatic bundled-skill seeding"
# Safe: this does not delete existing skills. A brand-new profile was created with --no-skills already.
& hermes -p $ProfileName skills opt-out
if ($LASTEXITCODE -ne 0) {
    Write-Warning "Could not opt out of future bundled-skill seeding; this is non-fatal."
}

Write-Step "Validating Hermes configuration"
& hermes -p $ProfileName config check
if ($LASTEXITCODE -ne 0) {
    Write-Warning "hermes config check reported an issue. Review before using the profile."
}

& hermes -p $ProfileName doctor
if ($LASTEXITCODE -ne 0) {
    Write-Warning "hermes doctor reported one or more issues. Some optional providers/tools may simply be unconfigured."
}

Write-Step "Effective CLI tools"
& hermes -p $ProfileName tools --summary

Write-Step "Configuration completed"
Write-Host "Active profile : $ProfileName" -ForegroundColor Green
Write-Host "Project path   : $ProjectPath" -ForegroundColor Green
Write-Host "Config path    : $configPath" -ForegroundColor Green
Write-Host "SOUL path      : $soulPath" -ForegroundColor Green
Write-Host ""
Write-Host "This script intentionally did NOT change model/provider authentication." -ForegroundColor Yellow
Write-Host "Next step: configure OpenAI Codex / ChatGPT subscription authentication with:" -ForegroundColor Yellow
Write-Host "  hermes -p $ProfileName model" -ForegroundColor White
Write-Host ""
Write-Host "After authentication, run:" -ForegroundColor Yellow
Write-Host "  .\setup\hermes\Verify-HermesTradingBot.ps1 -ProfileName $ProfileName -ProjectPath `"$ProjectPath`"" -ForegroundColor White

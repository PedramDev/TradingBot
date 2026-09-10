# Hermes configuration for TradingBot

This folder configures a dedicated Hermes profile for this repository.

## Local policy

Local development is native Windows:

- `dotnet` runs on Windows.
- PostgreSQL runs natively on Windows.
- Unit/integration tests do not use Docker.
- Docker is reserved for production/deployment work.

## Configure

Open PowerShell in the repository root and run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\setup\hermes\Configure-HermesTradingBot.ps1
```

If the repository is elsewhere:

```powershell
.\setup\hermes\Configure-HermesTradingBot.ps1 -ProjectPath "C:\Projects\TradingBot"
```

The script:

- creates/selects a `tradingbot` Hermes profile;
- keeps terminal execution local;
- binds gateway/cron cwd to the project;
- enables smart approvals and secret redaction;
- enables Hermes checkpoints;
- requires approval for persistent memory/skill writes;
- tunes context compression for long coding sessions;
- enables coding-focused execution guidance;
- limits delegation;
- limits CLI toolsets to repository-development capabilities;
- installs a project-specific `SOUL.md`;
- does **not** touch model/provider authentication.

Existing `config.yaml` and `SOUL.md` are backed up before replacement when present.

## Connect ChatGPT Plus / Codex

After the profile configuration succeeds:

```powershell
hermes -p tradingbot model
```

Select the OpenAI Codex / ChatGPT subscription authentication flow and complete OAuth.

Do not share device codes, access tokens, refresh tokens, or `auth.json`.

## Verify

```powershell
.\setup\hermes\Verify-HermesTradingBot.ps1
```

The verification script checks the profile configuration, toolsets, Hermes doctor, prompt size, project context, and auth/provider status.

## Start the project

From the repository root:

```powershell
hermes -p tradingbot chat
```

Then send the contents of:

```text
prompts/FIRST_MESSAGE.txt
```

The first implementation phase must remain P0 only.

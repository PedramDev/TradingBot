# TradingBot — Hermes Starter Pack

این بسته برای شروع پروژه ربات تحلیل/معامله با Hermes آماده شده است.

## Stack قطعی

- C#
- .NET 10 LTS
- ASP.NET Core
- .NET Worker Services
- PostgreSQL
- Npgsql
- EF Core برای transactional/domain persistence
- Dapper/Npgsql برای مسیرهای performance-critical
- xUnit
- PostgreSQL Native Windows برای Development/Integration Tests
- Docker / Docker Compose فقط برای Production/Deployment
- Modular Monolith در نسخه اول

## محدودیت‌های مهم

Python در Core پروژه مجاز نیست مگر با تأیید صریح مالک پروژه برای یک ابزار کاملاً ایزوله.

Docker و Testcontainers در محیط Local Development/Test استفاده نمی‌شوند. PostgreSQL به‌صورت Native Windows Service اجرا می‌شود. Docker فقط برای Production و validation مربوط به deployment مجاز است.

## شروع کار با Hermes

1. این پوشه را Extract کن.
2. یک Git repository در همین پوشه بساز.
3. Hermes را با working directory همین repository اجرا کن.
4. Hermes فایل `.hermes.md` را به عنوان context اصلی پروژه می‌خواند.
5. اولین پیام موجود در `prompts/FIRST_MESSAGE.txt` را برای Hermes ارسال کن.
6. اجازه نده Hermes چند Phase را هم‌زمان پیاده‌سازی کند.
7. در پایان هر Phase:
   - همه تست‌ها باید Pass شوند.
   - Roadmap باید Update شود.
   - Decisions باید Update شود.
   - یک Git commit ایجاد شود.

## فایل‌های اصلی

- `.hermes.md` — قوانین اجباری Hermes
- `AGENTS.md` — نسخه portable قوانین Agent
- `docs/MASTER_SPEC.md` — Specification کل پروژه
- `docs/ARCHITECTURE.md` — معماری فنی
- `docs/ROADMAP.md` — ترتیب اجرای Phaseها
- `docs/DOMAIN_MODEL.md` — Domain Model
- `docs/DATABASE.md` — طراحی PostgreSQL
- `docs/STRATEGY_RULES.md` — قواعد طراحی Strategy و مفاهیم
- `docs/TESTING.md` — سیاست تست
- `docs/ENVIRONMENTS.md` — سیاست Local/Production و PostgreSQL تست
- `docs/RESEARCH.md` — Backtest/Research/Validation
- `docs/EXECUTION_SAFETY.md` — قواعد Paper/Live/Execution
- `docs/DECISIONS.md` — Architecture Decision Log
- `docs/DEFINITION_OF_DONE.md` — شرایط اتمام هر Phase
- `prompts/FIRST_MESSAGE.txt` — اولین دستور به Hermes
- `prompts/PHASE_COMMAND_TEMPLATE.md` — Template شروع هر Phase

## اصل پروژه

هدف، اثبات ایده‌های اولیه نیست. هدف ساخت یک Research Platform است که بتواند با داده نشان دهد کدام Featureها و Setupها واقعاً Edge دارند.

سه سؤال اصلی Strategy:

1. WHERE — کجا معامله ارزش بررسی دارد؟
2. WHEN — چه زمانی ورود معتبر است؟
3. HOW — معامله چگونه اجرا و مدیریت شود؟

تا قبل از عبور از Backtest، Walk-Forward، Robustness، Paper Trading و Shadow Trading، Live Auto Trading ممنوع است.

## P0 build and test commands

Prerequisites:

- Windows with the .NET SDK selected by `global.json`;
- native PostgreSQL running locally for integration tests;
- development connection `ConnectionStrings:TradingBotDb` in `appsettings.Development.json`;
- integration administrator connection `ConnectionStrings:TestAdmin` in `tests/TradingBot.IntegrationTests/appsettings.json`.

Run the complete P0 verification from PowerShell:

```powershell
.\scripts\Verify-P0.ps1
```

Run restore, build, and unit tests without PostgreSQL:

```powershell
.\scripts\Verify-P0.ps1 -UnitOnly
```

Run the complete P1 verification, including all P0 regressions, formatting,
EF model-drift validation, package vulnerability checks, and Git whitespace checks:

```powershell
.\scripts\Verify-P1.ps1
```

Run the complete P2 verification, including all prior-phase regressions:

```powershell
.\scripts\Verify-P2.ps1
```

Run the complete P3 verification, including all prior-phase regressions:

```powershell
.\scripts\Verify-P3.ps1
```

Equivalent CI-ready commands are:

```powershell
dotnet tool restore
dotnet restore TradingBot.sln
dotnet build TradingBot.sln --configuration Release --no-restore
dotnet test tests/TradingBot.UnitTests/TradingBot.UnitTests.csproj --configuration Release --no-build --no-restore
dotnet test tests/TradingBot.IntegrationTests/TradingBot.IntegrationTests.csproj --configuration Release --no-build --no-restore
```

The integration harness creates a unique `tradingbot_test_<id>` database, applies EF Core migrations, and drops it in teardown. It refuses non-local admin hosts, any admin database other than `postgres`, and unsafe test database names. Docker and Testcontainers are not used.

Standard .NET environment variables override JSON configuration, for example `ConnectionStrings__TradingBotDb` and `ConnectionStrings__TestAdmin`. The canonical local application target is `localhost:5432/trading_bot` with username `trading_bot`; credentials remain external to the repository. `Verify-P0.ps1` also imports a Windows user-scoped `ConnectionStrings__TestAdmin` into its child test process when no process override exists. Development and integration-test configuration are separate. No passwordless PostgreSQL administrator connection belongs in Production configuration.

## Hermes profile configuration

A PowerShell setup is included under `setup/hermes/`.

From the repository root:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\setup\hermes\Configure-HermesTradingBot.ps1
```

This configures a dedicated `tradingbot` profile without changing provider authentication. After that, use `hermes -p tradingbot model` to connect the OpenAI Codex / ChatGPT subscription provider, then run `setup/hermes/Verify-HermesTradingBot.ps1`.

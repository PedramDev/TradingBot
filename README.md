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
## Hermes profile configuration

A PowerShell setup is included under `setup/hermes/`.

From the repository root:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\setup\hermes\Configure-HermesTradingBot.ps1
```

This configures a dedicated `tradingbot` profile without changing provider authentication. After that, use `hermes -p tradingbot model` to connect the OpenAI Codex / ChatGPT subscription provider, then run `setup/hermes/Verify-HermesTradingBot.ps1`.

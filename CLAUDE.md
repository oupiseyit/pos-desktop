# CLAUDE.md

pos-desktop - a standalone point-of-sale app for one Windows PC (cashier + back office in one program).
Desktop port of [pos-system](https://github.com/oupiseyit/pos-system). Full plan: docs/PLAN.md.

## Tech Stack
 - .NET 10, C#, WinForms
 - Database: SQLite (file at %LocalAppData%\PosDesktop\pos.db)
 - ORM: EF Core (code-first migrations)
 - Hashing: BCrypt.Net-Next
 - Tests: xUnit
 - Deploy: `dotnet publish -r win-x64 --self-contained -p:PublishSingleFile=true`

## Rules
 - Never change the stack without asking
 - Money is `decimal`, never `double`/`float`. Totals are computed only in `Domain/Totals.cs`
 - Never edit an applied migration; add a new one

## Code style
- Nullable enabled, warnings as errors, no `dynamic`/`object` escape hatches
- Validate all input in the service layer (throw `ValidationException`)
- Tests for all business logic
- One task per commit

## UI design
- Build screens to match docs/mockups/<screen>.html
- Colors and fonts come from docs/mockups/styles.css tokens, kept in Theme.cs

## Progress rule
- When a task is finished AND verified, tick it in docs/CHECKLIST.md
- Never tick unverified work. UI work is verified only by running it on Windows.

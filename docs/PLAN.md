# Plan: Standalone C# WinForms POS (local PC, SQLite)

## Context
The user wants the POS system as a single standalone Windows desktop app: cashier and back office in one WinForms program, writing directly to a local SQLite file, with no Node API, Docker or server. The existing TypeScript repo (`oupiseyit/pos-system`) stays unchanged. The desktop app lives in a **new public GitHub repo `oupiseyit/pos-desktop`**, cloned to `~/Documents/001-Pisey/015-Claude/Projects/pos-desktop`.

## Step 0: Create the repo
```bash
cd ~/Documents/001-Pisey/015-Claude/Projects
gh repo create oupiseyit/pos-desktop --public --clone --gitignore VisualStudio \
  --description "Standalone C# WinForms POS (SQLite, local PC)"
```
First commit:
- this plan as `docs/PLAN.md`
- `README.md`
- `CLAUDE.md`, with the stack (.NET 10 WinForms, EF Core SQLite, xUnit) and the same rules as pos-system (never change the stack without asking, one task per commit, tests for business logic)
- `docs/CHECKLIST.md`, with the build steps below

Then push to `main`. Design references (`mockups/v2`, `docs/04-database-schema.md`, `totals.ts`, routes) are read from the sibling `../pos-system` checkout, not copied. Exception: `mockups/v2` is copied into `docs/mockups/` so the repo stands alone.

Because there is one PC and no server, some web features no longer apply:
- **Offline sync:** dropped. Sale fields `syncedAt`/`syncedById` go, and so does screen a8 "Needs attention".
- **Device setup (a1):** dropped. `deviceCode` becomes a fixed setting, for example `PC1`, kept in the receipt number.
- **JWT/bearer auth:** dropped. Login sets an in-memory `Session.CurrentUser`, and role checks happen in the forms.

## Stack
- .NET 10, WinForms, C# with `<Nullable>enable</Nullable>` and warnings treated as errors (the equivalent of TS strict with no `any`).
- **EF Core + Microsoft.EntityFrameworkCore.Sqlite**: the closest match to Prisma, with code-first migrations. The DB file lives at `%LocalAppData%\PosDesktop\pos.db`.
- **BCrypt.Net-Next** for password and PIN hashes, the same algorithm family as the API.
- **xUnit** for business logic tests.
- Validation: plain guard methods in the services throw `ValidationException`, and the forms show the message. Zod's role at the request boundary now belongs to the service layer.

## Layout
```
pos-desktop/                 (repo root)
  PosDesktop.slnx
  Directory.Build.props      nullable, warnings-as-errors, EnableWindowsTargeting
  PosDesktop.Core/           net10.0 class library (no UI, runs/tests on any OS)
    Data/PosDb.cs            DbContext + entities (port of prisma/schema.prisma)
    Data/Migrations/
    Domain/Totals.cs         port of apps/api/src/totals.ts
    Domain/SaleService.cs, StockService.cs, AuthService.cs, ReportService.cs
    Seed.cs                  first-run admin + dev data (mirrors apps/api/src/seed.ts)
  PosDesktop/                net10.0-windows WinForms exe, references Core
    Forms/Pos/*              a2 PIN login, a3 Sell, a4 Customer, a5 Pay, a6 Receipt, a7 Recent sales
    Forms/Admin/*            b1 Login, b2 Dashboard … b10 Settings
    Theme.cs                 colors/fonts copied from docs/mockups/styles.css tokens
  PosDesktop.Tests/          xUnit (net10.0), references Core only
```
Core is split from the exe because a test project that references a `-windows` project needs the Windows Desktop runtime, which can't run on macOS.

## Porting map (reuse the logic and change only the syntax)
| Source | Target | Notes |
|---|---|---|
| `prisma/schema.prisma` | `Data/PosDb.cs` | Same tables and enums. Guid ids. `decimal` money is stored as TEXT/decimal through the EF converter so nothing goes through double. Drop the sync fields. |
| `apps/api/src/totals.ts` `computeTotals` | `Domain/Totals.cs` | C# `decimal` makes the cents conversion unnecessary. Per-line tax is `Math.Round(net * rate / 100, 2, MidpointRounding.AwayFromZero)`, which gives the same results as the TS half-up rounding. |
| `apps/api/src/routes/sales.ts` POST | `SaleService.Complete()` | Same checks: discount ≤ line, payments sum = total, cash tendered ≥ amount. One transaction writes the sale, items, payments, stock decrement and StockMovement(SALE). Stock may go negative. |
| sales void route | `SaleService.Void()` | Manager or above. Puts the stock back with StockMovement(RETURN). |
| `routes/inventory.ts` | `StockService` | Receive and adjust write movements. |
| `routes/auth.ts` + `auth.ts` | `AuthService` | Email+password for the back office and PIN for the POS. Keeps `failedPinAttempts`/`lockedUntil` lockout. |
| `routes/reports.ts` | `ReportService` | Same queries in LINQ. Local timezone comes from Setting. |
| `routes/products, categories, customers, users, settings` | Forms work directly through `PosDb` with service guards | |
| `mockups/v2/*.html` | Forms | Match each layout with TableLayoutPanel/FlowLayoutPanel/DataGridView. Tokens come from `styles.css`. |

Receipt printing uses `PrintDocument`, the native API with no extra library. Barcode scanners act as keyboard wedges (see `docs/barcode-scanner.md`), so the Sell screen's search box catches Enter.

## Build order (one commit per step)
1. Scaffold the solution (`dotnet new sln`, `winforms`, `xunit`) in the new repo.
2. `Totals.cs` and its tests, ported from the existing totals test cases.
3. DbContext, initial migration and seed.
4. AuthService, then the PIN login (a2) and back-office login (b1).
5. Products, categories and settings (b3, b4, b10).
6. Sell → Customer → Pay → Receipt (a3–a6) with SaleService and tests.
7. Inventory (b5), with StockService tests.
8. Sales list and void (a7, b6), customers (b7), staff (b9).
9. Dashboard and reports (b2, b8), with ReportService tests.
10. Publish: `dotnet publish -r win-x64 --self-contained -p:PublishSingleFile=true` produces one .exe.

Each step is ticked in pos-desktop's own `docs/CHECKLIST.md` only after verification. The pos-system checklist artifact is left alone.

## Caveat
The dev machine is a Mac. WinForms **builds** there with `<EnableWindowsTargeting>true</EnableWindowsTargeting>` and the xUnit domain tests **run** there. **Running the UI needs Windows** (a Windows PC or VM such as Parallels or UTM). UI checks happen on that machine.

## Verification
- `gh repo view oupiseyit/pos-desktop` shows the repo as public, with the plan and checklist on `main`.
- `dotnet test` from the repo root on the Mac: totals parity with the TS cases, sale invariants (sum of payments = total, stock decremented, movement rows written, void restores stock), PIN lockout.
- On Windows: run the exe, seed, sign in with PIN 1234, sell 2 items with cash, check the change and receipt, see stock drop in Inventory, void the sale as manager and see stock come back, and confirm the report shows the sale.
- `dotnet publish` produces one exe that runs on a clean Windows PC with no .NET installed.

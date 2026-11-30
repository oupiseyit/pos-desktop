# pos-desktop

A standalone point-of-sale app for one Windows PC. The cashier till and the manager back office are one WinForms program, with data in a local SQLite file. It needs no server, no Docker and no internet.

This is the desktop port of [pos-system](https://github.com/oupiseyit/pos-system) (the web version).

**Stack:** .NET 10 · C# WinForms · EF Core 10 · SQLite · xUnit

**Status:** in development. Working so far: first-run setup, PIN and back-office sign-in, products, categories, settings, inventory (receive, count, movements, low stock), the full sale flow (sell → customer → pay → receipt), recent sales with reprint and void, sales history, customers, staff, dashboard and reports with CSV export. Still to come: a verified run on Windows and a single-file .exe build. See [docs/CHECKLIST.md](docs/CHECKLIST.md) and [docs/PLAN.md](docs/PLAN.md).

## Run (Windows)

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project PosDesktop
```

On first start the app asks you to create the owner account. Tick **Add demo data** to get sample products, customers and two staff accounts:

| Account | Sign in with | Where |
|---|---|---|
| Owner (Admin) | the email and password you chose | Back office |
| Manager | `manager@shop.local` + owner's password, or PIN `1234` | Back office / POS |
| Cashier | PIN `1234` | POS |

The database is a single file at `%LocalAppData%\PosDesktop\pos.db`. Delete it to start over. Receipts print to the Windows default printer.

### POS keys

| Key | Action |
|---|---|
| Type / scan + Enter | Add the product (exact barcode or SKU, or the only match) |
| F4 | Attach customer |
| F9 | Pay |
| Enter (pay dialog) | Complete sale |
| Enter (receipt) | New sale |
| Esc | Clear search |

## Develop (any OS)

```bash
dotnet build      # the WinForms project builds on macOS/Linux too
dotnet test       # business logic tests (PosDesktop.Core)
dotnet ef migrations add <Name> -p PosDesktop.Core -s PosDesktop.Core -o Data/Migrations
```

| Project | What |
|---|---|
| `PosDesktop.Core` | Data (EF Core + SQLite) and domain services. No UI, runs anywhere |
| `PosDesktop` | WinForms app (Windows only at runtime) |
| `PosDesktop.Tests` | xUnit tests for Core |

Screen designs are in [docs/mockups](docs/mockups/index.html).

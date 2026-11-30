# pos-desktop

A standalone point-of-sale app for one Windows PC. The cashier till and the manager back office are one WinForms program, with data in a local SQLite file. It needs no server, no Docker and no internet.

This is the desktop port of [pos-system](https://github.com/oupiseyit/pos-system) (the web version).

**Stack:** .NET 10 · C# WinForms · EF Core 10 · SQLite · xUnit

**Status:** in development. Working so far: first-run setup, PIN and back-office sign-in, products, categories, settings, inventory (receive, count, movements, low stock), the full sale flow (sell → customer → pay → receipt), recent sales with reprint and void, sales history, customers, staff, dashboard and reports with CSV export, and a single-file `POS.exe` build. Still to come: a verified run of every screen on Windows. See [docs/CHECKLIST.md](docs/CHECKLIST.md) and [docs/PLAN.md](docs/PLAN.md).

## Install on a shop PC

**Easiest:** download `POS.exe` from the latest [release](https://github.com/oupiseyit/pos-desktop/releases). Every push to `main` also builds it: open the run under [Actions](https://github.com/oupiseyit/pos-desktop/actions) and download the `POS-…` artifact.

To publish a release (tests run, then `POS.exe` is built on Windows and attached):

```bash
git tag v1.0.0 && git push origin v1.0.0
```

Or build it yourself (on Windows, macOS or Linux, with the .NET 10 SDK):

```bash
dotnet publish PosDesktop -c Release -r win-x64 -o publish
```

This produces **one file, `publish/POS.exe`** (about 55 MB). It includes .NET and SQLite, so the shop PC needs nothing installed.

1. Copy `POS.exe` to the shop PC, e.g. `C:\POS\POS.exe`, and make a desktop shortcut.
2. Set the receipt printer as the Windows default printer.
3. Start it and create the owner account.

The exe isn't code-signed, so Windows SmartScreen may say "Windows protected your PC" the first time. Click **More info → Run anyway**.

**Back up** `%LocalAppData%\PosDesktop\pos.db`: it holds all the shop's data. Copy it while the app is closed. To update the app, replace `POS.exe`; the database is kept and upgraded automatically on the next start.

## Run from source (Windows)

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

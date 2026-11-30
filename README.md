# pos-desktop

A standalone point-of-sale app for one Windows PC. The cashier till and the manager back office are one WinForms program, with data in a local SQLite file. It needs no server, no Docker and no internet.

This is the desktop port of [pos-system](https://github.com/oupiseyit/pos-system) (the web version).

**Stack:** .NET 10 · C# WinForms · EF Core · SQLite · xUnit

**Status:** planning. See [docs/PLAN.md](docs/PLAN.md) and [docs/CHECKLIST.md](docs/CHECKLIST.md).

## Develop
- Build and test on any OS: `dotnet build`, `dotnet test`
- Running the UI needs Windows

Screen designs are in [docs/mockups](docs/mockups/index.html).

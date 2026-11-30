# Checklist

Steps from [PLAN.md](PLAN.md). One commit per step. Tick only when verified.

- [x] 0. Repo created, plan, CLAUDE.md, mockups
- [x] 1. Scaffold solution (Core lib + WinForms exe + xUnit): builds clean, test runner works on Mac
  - [ ] Windows: exe launches and shows the placeholder window
- [x] 2. `Totals.cs` + tests (parity with pos-system `totals.ts`): 6 tests pass
- [x] 3. DbContext, initial migration, seed: 6 DB tests pass (seed idempotent, stock = Σ movements, money exact in SQL)
- [x] 4. AuthService (first-run owner, back-office login, PIN with 5-try / 15-min lockout): 7 tests pass
  - [ ] Windows: first-run screen, PIN login (a2) and back-office login (b1) work and match the mockups
- [x] 5. CatalogService (products, categories, settings: validation + roles): 9 tests pass
  - [ ] Windows: back-office shell, Products (b3), Categories (b4) and Settings (b10) pages work
- [x] 6. Cart, PayState, SaleService, CustomerService, Receipt: 27 tests pass (totals, split pay, stock + movements, all-or-nothing)
  - [ ] Windows: Sell (a3), Customer (a4), Pay (a5), Receipt (a6) + printing, Settings live preview
- [x] 7. StockService (receive, count, movements, low stock) + shared scan lookup: 8 tests pass (stock = Σ movements holds)
  - [ ] Windows: Inventory (b5) Receive / Count / Movements / Low stock tabs work
- [x] 8. Sales list + void, customers (edit/delete/history), StaffService: 10 tests pass (void returns stock once, self-demote blocked)
  - [ ] Windows: Recent sales (a7), Sales (b6), Customers (b7), Staff (b9) work; reprint + void from both
- [x] 9. ReportService (daily, products, cashiers, payments + expected cash, low stock, inventory value) + CSV: 6 tests pass
  - [ ] Windows: Dashboard (b2) and Reports (b8) pages work, CSV opens in Excel
- [x] 10. Single-file self-contained publish: `POS.exe` (win-x64, 55 MB, SQLite bundled) builds from macOS
  - [ ] Windows: `POS.exe` runs on a clean PC with no .NET installed

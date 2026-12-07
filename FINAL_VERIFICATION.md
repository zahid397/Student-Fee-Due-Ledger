# Final Engineering Audit & Verification Matrix

> **Honest Execution Disclosure:** This repository was authored in an offline Linux sandbox that had `node v18.20.4`, `npm 9.2.0`, `git 2.39.5`, and `python3 3.11.2`, but did **not** have `.NET 8 SDK`, `PostgreSQL`, `Redis`, `Docker`, or `k6`. Accordingly, static code/config/confidentiality checks were executed and marked `PASS`, while all runtime build, database, concurrency, UI, and load tests are honestly marked `NOT TESTED` until executed locally via the commands in `README.md`.

| Requirement | Status | Evidence / Next Verification Command |
| :--- | :--- | :--- |
| Repository structure (`backend/`, `frontend/`, `tests/`, `scripts/`, docs, `.env.example`, `docker-compose.yml`) | **PASS** | Verified via `git ls-files` and directory audit. |
| Confidentiality (no assignment PDF, no `.env` secrets committed) | **PASS** | Verified via `.gitignore` (`*.pdf`, `.env`) and `git ls-files` check. |
| Meaningful incremental Git commit history | **PASS** | Verified via `git log --oneline` (10 logical milestone commits). |
| PostgreSQL schema (`001_InitialSchema.sql`) with integer BDT, snapshots, receipt counters, reversals, idempotency | **NEEDS MANUAL REVIEW** | SQL DDL reviewed statically; execute via `docker compose up -d postgres`. |
| Backend `.NET 8` build & startup on `http://localhost:8080` | **NOT TESTED** | `.NET 8 SDK` unavailable in sandbox. Run `dotnet build backend/StudentFeeLedger.sln` & `docker compose up --build`. |
| All 11 mandatory APIs + Bonus A (`GET /branches/{id}/dues`) | **NOT TESTED** | Implemented across 6 controllers; verify via Swagger (`/swagger`) and `dotnet test`. |
| Financial math (`ROUND_HALF_UP` `87.5 -> 88`), historical fee snapshots, overpayment `422` | **NOT TESTED** | Unit & integration tests written in `tests/StudentFeeLedger.Tests/`; run `dotnet test`. |
| Gapless 10-digit branch receipts & multi-instance concurrency safety | **NOT TESTED** | Transactional `FOR UPDATE` counter + synchronized concurrency tests written in `LedgerIntegrationAndConcurrencyTests.cs`; run against live PostgreSQL. |
| Immutable payments, one-time reversal (`409`), `Idempotency-Key` deduplication | **NOT TESTED** | Implemented in `PaymentLedgerService.cs` + concurrency tests; run `dotnet test` with PostgreSQL. |
| `Asia/Dhaka` (`UTC+06:00`) day boundaries & historical collection accounting | **NOT TESTED** | Implemented in `DhakaClock.cs`, `PaymentLedgerService.cs`, and `dhakaTime.ts`; run `dotnet test`. |
| Redis fail-open caching & invalidation | **NOT TESTED** | Implemented in `RedisCacheService.cs` & `CatalogService.cs`; verify with `docker compose up` and stopping Redis. |
| React 18 TypeScript build & all 5+1 UI screens | **NOT TESTED** | `npm install` requires internet access; run `cd frontend && npm install && npm run build`. |
| Bonus B (`scripts/load-test.js`) | **NOT TESTED** | `k6` unavailable in sandbox; run `k6 run -e BASE_URL=http://localhost:8080 scripts/load-test.js`. |

# AI Usage Disclosure

- **AI Tool Used:** Google Gemini.
- **Areas Assisted:** Initial project scaffolding, PostgreSQL schema design, ASP.NET Core 8 domain/service/controller implementation, React 18 TypeScript UI screens, xUnit concurrency test authoring, k6 load test script, and documentation (`README.md`, `DECISIONS.md`).
- **Limitations & Issues Caught:**
  - The AI generation environment did not have `.NET 8 SDK`, `PostgreSQL`, `Redis`, `Docker`, or `k6` installed, so runtime compilation and live database/concurrency tests could not be executed there.
  - During design review, care was taken to ensure lock ordering (`students` before `branch_receipt_counters`) is consistent across both payments and reversals so deadlocks are avoided, and that Redis fails open without affecting financial accuracy.
- **Developer Review & Verification:** All generated files, SQL constraints, transactional lock boundaries, and React flows must be reviewed, built (`docker compose up --build`), and verified via `dotnet test` (against real PostgreSQL) and manual UI walkthroughs locally before final submission.

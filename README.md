# Student Fee & Due Ledger

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![React 18](https://img.shields.io/badge/React-18%20%2B%20TypeScript-61DAFB?logo=react&logoColor=black)
![PostgreSQL 16](https://img.shields.io/badge/PostgreSQL-16-336791?logo=postgresql&logoColor=white)
![Redis 7](https://img.shields.io/badge/Redis-7%20Cache-DC382D?logo=redis&logoColor=white)
![Docker Compose](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)

A multi-branch financial transaction system for student enrollment, historical fee snapshots, concurrent payment collection, immutable reversals, gapless 10-digit branch receipt numbering, and `Asia/Dhaka` (`UTC+06:00`) daily collection accounting.

---

## Architecture Overview

```text
┌──────────────────────────────────────────────────────────────────────────────┐
│                     React 18 + TypeScript + Vite UI (:5173)                  │
│  [Cashier Branch Selector] │ Admin │ Enroll │ Students │ Collections │ Dues  │
│   • Double-click lock + Idempotency-Key   • Strict Asia/Dhaka UI formatting  │
└───────────────────────────────────────┬──────────────────────────────────────┘
                                        │ HTTP / JSON (VITE_API_BASE_URL)
                                        ▼
┌──────────────────────────────────────────────────────────────────────────────┐
│                   ASP.NET Core 8 Web API (:8080, Stateless)                  │
│  • GlobalExceptionMiddleware (404 / 409 / 422 / 500 JSON)                    │
│  • CatalogService ──────────────────────────────► Redis 7 (Fail-Open Cache)  │
│  • StudentEnrollmentService (Fee Snapshots, ROUND_HALF_UP Integer BDT)       │
│  • PaymentLedgerService (READ COMMITTED + Row Locks + Idempotency)           │
└───────────────────────────────────────┬──────────────────────────────────────┘
                                        │ Authoritative ACID Transactions
                                        ▼
┌──────────────────────────────────────────────────────────────────────────────┐
│                          PostgreSQL 16 (Authoritative)                       │
│  • Lock Order #1: students (FOR UPDATE)     -> Prevents overpayment & races  │
│  • Lock Order #2: branch_receipt_counters   -> Gapless 10-digit receipts     │
│  • Immutable payments + UNIQUE payment_reversals + idempotency_records       │
└──────────────────────────────────────────────────────────────────────────────┘
```

---

## Core Financial & Concurrency Guarantees

| Guarantee | Implementation |
| :--- | :--- |
| **Exact Whole BDT Math** | All money stored as PostgreSQL `BIGINT` (`long` in C#). Discount uses `decimal` with `MidpointRounding.AwayFromZero` (`87.5 -> 88`). Zero binary floats. |
| **Immutable Fee Snapshots** | Course prices at enrollment are copied into `enrollment_courses.fee_snapshot`; updating `courses.current_fee` never alters prior students. |
| **Gapless 10-Digit Receipts** | Format: `BBBSSSSSSS` (3-digit immutable branch code + 7-digit zero-padded sequence, e.g. `0010000001`). Allocated inside the payment transaction via `SELECT ... FOR UPDATE` on `branch_receipt_counters`. Rolled-back payments never consume a number. |
| **Deadlock-Free Multi-Instance Locking** | Every payment/reversal locks `students` (`FOR UPDATE`) first, then `branch_receipt_counters` (`FOR UPDATE`) second—safe across multiple backend instances. |
| **Immutable Payments & One-Time Reversals** | Payments cannot be edited or deleted. Reversing inserts a row in `payment_reversals` (`UNIQUE(payment_id)`); duplicate reversals return `409 Conflict`. Reversed receipt numbers are never reused. |
| **Retry & Double-Click Safety** | Frontend disables buttons during mutations and sends a per-attempt `Idempotency-Key` header deduplicated transactionally in `idempotency_records`. |
| **Asia/Dhaka Accounting** | All timestamps stored in UTC (`TIMESTAMPTZ`) and bucketed by exact `Asia/Dhaka` (`UTC+06:00`) day boundaries. Reversals count on the reversal date at the original receiving branch without rewriting historical days. |
| **Fail-Open Redis Caching** | Branches and program/course catalogues are cached in Redis and invalidated on writes. Financial transactions remain 100% functional even if Redis is temporarily down. |

---

## Project Structure

```text
student-fee-ledger/
├── backend/
│   ├── StudentFeeLedger.sln
│   ├── Dockerfile
│   ├── Migrations/
│   │   └── 001_InitialSchema.sql          # Authoritative PostgreSQL DDL & constraints
│   └── StudentFeeLedger.Api/
│       ├── Controllers/                   # Thin REST controllers (11 mandatory + 1 bonus + /health)
│       ├── Domain/                        # Entities, FinancialCalculator, DhakaClock, Exceptions
│       ├── Data/                          # LedgerDbContext, DatabaseInitializer
│       ├── DTOs/                          # Request & response contracts
│       ├── Infrastructure/                # RedisCacheService (fail-open), GlobalExceptionMiddleware
│       ├── Services/                      # CatalogService, StudentEnrollmentService, PaymentLedgerService
│       └── Program.cs
├── frontend/
│   ├── Dockerfile
│   ├── nginx.conf
│   └── src/
│       ├── api/client.ts                  # Typed fetch client + friendly error translation
│       ├── components/                    # Layout (Cashier Branch dropdown), ErrorBoundary
│       ├── pages/                         # AdminSetup, Enrollment, StudentList, StudentDetail, DailyCollections, BranchDueReport
│       ├── types/api.ts
│       └── utils/dhakaTime.ts             # Strict Asia/Dhaka formatting + BDT formatter
├── tests/
│   └── StudentFeeLedger.Tests/            # xUnit unit, PostgreSQL integration & concurrency tests
├── scripts/
│   └── load-test.js                       # Bonus B: Reproducible k6 concurrent cashier load test
├── docker-compose.yml
├── .env.example
├── DECISIONS.md
├── AI_USAGE.md
└── FINAL_VERIFICATION.md
```

---

## API Reference (`http://localhost:8080`)

Swagger UI is available at `http://localhost:8080/swagger` in Development mode.

| # | Method | Endpoint | Description |
| :--- | :--- | :--- | :--- |
| 1 | `POST` | `/branches` | Create a branch (auto-assigns or validates 3-digit code & initializes receipt counter) |
| 2 | `GET` | `/branches` | List all branches (Redis cached) |
| 3 | `POST` | `/programs` | Create a program with one or more courses |
| 4 | `GET` | `/programs` | List programs, courses, and current fees (Redis cached) |
| 5 | `PATCH` | `/courses/{courseId}` | Update course fee (invalidates cache; preserves prior enrollment snapshots) |
| 6 | `POST` | `/students` | Enroll a student with selected courses and discount % |
| 7 | `GET` | `/students?search=...` | List students with payable, paid, and due (searchable by name or mobile) |
| 8 | `GET` | `/students/{studentId}` | Full student ledger: fee snapshots, payments, reversals, due |
| 9 | `POST` | `/students/{studentId}/payments` | Record payment (`Idempotency-Key` supported, `422` on overpayment/future date) |
| 10 | `POST` | `/payments/{paymentId}/reversal` | Reverse a payment with reason (`Idempotency-Key` supported, `409` on duplicate) |
| 11 | `GET` | `/branches/{branchId}/collections?date=YYYY-MM-DD` | Daily gross payments, reversals, and net collection for an `Asia/Dhaka` date |
| Bonus A | `GET` | `/branches/{branchId}/dues` | Total due for students enrolled at `branchId`, grouped by program |
| Health | `GET` | `/health` | PostgreSQL and Redis connectivity check |

---

## Prerequisites & Quick Start

### Option A: Full Stack with Docker Compose (Recommended)

```bash
cp .env.example .env
docker compose up --build
```

- **Backend API:** `http://localhost:8080` (`GET /health`)
- **Frontend UI:** `http://localhost:5173`
- **PostgreSQL:** `localhost:5432` (schema auto-initialized via `001_InitialSchema.sql`)
- **Redis:** `localhost:6379`

### Option B: Local Development (.NET 8 SDK + Node 18+ + Docker DBs)

1. Start PostgreSQL and Redis:
   ```bash
   cp .env.example .env
   docker compose up -d postgres redis
   ```
2. Run the .NET 8 backend on `http://localhost:8080`:
   ```bash
   cd backend/StudentFeeLedger.Api
   ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:8080 dotnet run
   ```
3. Run the React 18 frontend on `http://localhost:5173`:
   ```bash
   cd frontend
   npm install
   npm run dev
   ```

---

## Running Automated Tests & Load Test

### Unit, Integration & Concurrency Tests (xUnit)

```bash
# Run unit tests (no DB required)
dotnet test backend/StudentFeeLedger.sln

# Run full suite including real PostgreSQL integration & concurrency tests
TEST_POSTGRES_CONNECTION="Host=localhost;Port=5432;Database=student_fee_ledger;Username=ledger_user;Password=ledger_secret_change_me" \
  dotnet test backend/StudentFeeLedger.sln --verbosity normal
```

### Bonus B: Load Test (`k6`)

```bash
k6 run -e BASE_URL=http://localhost:8080 scripts/load-test.js
```

> **Verification Transparency Note:** Runtime execution (`dotnet test`, `docker compose up`, `k6 run`) was not executed inside the offline generation environment because `.NET SDK`, `PostgreSQL`, `Redis`, `Docker`, and `k6` were unavailable there. See [`FINAL_VERIFICATION.md`](FINAL_VERIFICATION.md) for exact verification statuses and local verification commands.

---

## Main UI Workflow

1. **Admin Setup (`/admin`):** Create branches and programs with courses, or update course fees.
2. **Select Cashier Branch:** Use the top-right dropdown to pick the active branch receiving payments.
3. **Enroll Student (`/enroll`):** Enter student name, mobile, enrollment branch, program, courses, and optional discount %.
4. **Student List (`/students`) & Details (`/students/:id`):** Search students, inspect historical fee snapshots, record payments (with optional backdated `receivedAt`), and reverse incorrect payments with a mandatory reason.
5. **Daily Collections (`/collections`):** Select branch and Bangladesh date to reconcile gross payments, reversals, and net cash.
6. **Branch Due Report (`/dues`):** Inspect program-wise outstanding dues by enrollment branch.

---

## Troubleshooting

- **Backend cannot reach PostgreSQL:** Confirm `docker compose ps` shows `ledger-postgres` as `healthy` and verify `ConnectionStrings__PostgreSql` in `.env`.
- **Frontend shows "Server unavailable":** Verify `VITE_API_BASE_URL=http://localhost:8080` and confirm `curl http://localhost:8080/health` returns `{"status":"ok",...}`.
- **Redis down:** The API intentionally fails open and serves all ledger operations directly from PostgreSQL; check `/health` to see `"redis": false`.

## Additional Documentation

- [`DECISIONS.md`](DECISIONS.md) — Architectural decisions, receipt algorithm, lock ordering, Redis strategy, and production roadmap.
- [`AI_USAGE.md`](AI_USAGE.md) — Honest disclosure of AI assistance and verification workflow.
- [`FINAL_VERIFICATION.md`](FINAL_VERIFICATION.md) — Requirement-by-requirement verification audit.

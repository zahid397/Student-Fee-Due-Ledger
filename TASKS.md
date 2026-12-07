# Acceptance Criteria & Implementation Tasks

## Mandatory Core Requirements
- [x] Normalized PostgreSQL schema with integer BDT money, fee snapshots, receipt counters, reversals, idempotency records
- [x] All 11 required API endpoints (`POST/GET /branches`, `POST/GET /programs`, `PATCH /courses/{courseId}`, `POST/GET /students`, `GET /students/{studentId}`, `POST /students/{studentId}/payments`, `POST /payments/{paymentId}/reversal`, `GET /branches/{branchId}/collections?date=YYYY-MM-DD`)
- [x] Exact integer BDT financial math with `ROUND_HALF_UP` (`87.5 -> 88`) and immutable enrollment fee snapshots
- [x] Gapless 10-digit branch receipt numbers (`3-digit branch code + 7-digit sequential counter`) via PostgreSQL `FOR UPDATE` transactional counter
- [x] Consistent row-level lock ordering (`students` -> `branch_receipt_counters`) for multi-instance & concurrent cashier safety
- [x] Immutable payments, one-time reversals (`409 Conflict` on duplicate), `Idempotency-Key` deduplication
- [x] `Asia/Dhaka` (UTC+06:00) calendar-day collection accounting (gross, reversals on reversal date at original branch, net)
- [x] Redis caching for branches & program catalogue with invalidation and fail-open resilience
- [x] React 18 + TypeScript frontend covering all 5 required screens + top cashier branch selector + double-click protection + Asia/Dhaka date rendering + friendly error handling
- [x] Unit, PostgreSQL integration, and synchronized concurrency xUnit tests
- [x] Docker Compose + `.env.example` + documentation (`README.md`, `DECISIONS.md`, `AI_USAGE.md`, `FINAL_VERIFICATION.md`)

## Bonus Features
- [x] Bonus A: Branch Due Report (`GET /branches/{branchId}/dues` + React UI screen grouped by program using enrollment branch)
- [x] Bonus B: Reproducible `k6` load-test script (`scripts/load-test.js`)

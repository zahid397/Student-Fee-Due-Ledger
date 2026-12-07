# Architectural & Engineering Decisions

## 1. Database Schema & Integer Monetary Precision
- **Whole Bangladeshi Taka (`BIGINT`):** All fee, discount, payable, and payment amounts are stored as 64-bit signed integers (`BIGINT` in PostgreSQL, `long` in C#). Binary floating-point types (`float`/`double`) are never used anywhere in the financial path.
- **Discount Precision (`NUMERIC(5,2)` + `ROUND_HALF_UP`):** `discount_percent` is constrained to `[0, 100]` with at most 2 decimal places. Discount calculation uses C# `decimal` arithmetic and `Math.Round(rawDiscount, 0, MidpointRounding.AwayFromZero)` so exact `.5` values round upward (`87.5 -> 88`).
- **Schema-Enforced Invariants:** `CHECK` constraints enforce `total_payable = total_fee - discount_amount`, `amount > 0`, 3-digit branch codes, 10-digit receipt numbers, non-empty reversal reasons, and `UNIQUE (payment_id)` on `payment_reversals`.

## 2. Historical Fee Snapshot Design
- When a student enrolls (`POST /students`), each selected course's `current_fee` and `name` are copied into `enrollment_courses (fee_snapshot, course_name)`, and `students` stores immutable `total_fee`, `discount_percent`, `discount_amount`, and `total_payable`.
- Updating a course fee (`PATCH /courses/{courseId}`) only modifies `courses.current_fee` and invalidates the Redis program catalogue cache. Existing enrollments, payables, and due balances are never affected.

## 3. Gapless 10-Digit Branch Receipt Numbering
- **Format:** `BBBSSSSSSS` — a fixed, immutable 3-digit branch code (`001`–`999`) concatenated with a 7-digit zero-padded sequential counter (`0000001`–`9999999`), e.g. `0010000001`.
- **Capacity Limits:** Supports up to 999 branches and 9,999,999 receipts per branch, enforced in both domain logic (`FinancialCalculator.FormatReceiptNumber`) and PostgreSQL `CHECK` constraints.
- **Why PostgreSQL Transactional Counter (`FOR UPDATE`) instead of alternatives:**
  - `SEQUENCE` / `SERIAL` are **rejected** because rolled-back transactions permanently consume sequence values, creating audit gaps.
  - `MAX(receipt_number) + 1` is **rejected** due to race conditions under concurrent inserts.
  - `Redis INCR` is **rejected** because Redis cannot participate in PostgreSQL transaction rollbacks and risks gaps/loss on failover.
  - In-memory locks are **rejected** because production runs multiple backend instances.
- **Transaction Guarantee:** `branch_receipt_counters` is locked with `SELECT ... FOR UPDATE` and incremented inside the exact same PostgreSQL transaction that validates due and inserts the `payments` row. If validation fails or the transaction rolls back, the counter increment rolls back automatically—producing zero gaps and zero duplicates.
- **Trade-off:** Serializes receipt allocation *per branch* during the brief commit window (typically a few milliseconds). Different branches operate in parallel without contending on each other's counter rows.

## 4. Concurrency Control & Deterministic Lock Ordering
- **Isolation Level:** `READ COMMITTED` combined with explicit PostgreSQL row-level locks (`SELECT ... FOR UPDATE`).
- **Consistent Lock Order (Deadlock Prevention):**
  1. **First:** Lock `students` row (`WHERE id = @studentId FOR UPDATE`). This serializes all concurrent payments and reversals for the same student across all backend instances, ensuring due validation always sees the latest committed balance.
  2. **Second (payments only):** Lock `branch_receipt_counters` row (`WHERE branch_id = @branchId FOR UPDATE`) only *after* overpayment and idempotency checks pass, minimizing lock hold time on the branch counter.
- Because every transaction acquires `students` before `branch_receipt_counters` (and reversals only acquire `students`), circular wait deadlocks between payment and reversal transactions cannot occur.

## 5. Immutable Payments, Reversals & Idempotency
- Payments are append-only; no `PUT`/`PATCH`/`DELETE` endpoint exists for payments.
- Reversals insert a row into `payment_reversals` with a `UNIQUE (payment_id)` constraint. Concurrent or repeated reversal attempts return `409 Conflict`, and the original payment's receipt number remains permanently bound to it and is never reused.
- **Idempotency (`Idempotency-Key` header):** Checked and persisted inside the locked transaction in `idempotency_records (idempotency_key, operation)`. Replaying the same key with the same payload returns the stored status/body without duplicating the payment or reversal; reusing a key with a different payload returns `409 Conflict`.

## 6. Redis Cache Strategy
- **Cached Data:** `GET /branches` (`catalog:branches:v1`) and `GET /programs` (`catalog:programs:v1`) with a 10-minute TTL.
- **Invalidation:** `POST /branches` deletes `catalog:branches:v1`; `POST /programs` and `PATCH /courses/{courseId}` delete `catalog:programs:v1`.
- **Non-Authoritative & Fail-Open:** Financial balances, due checks, receipt counters, and idempotency records are **never** served from Redis. If Redis is down, `RedisCacheService` logs a warning and falls back directly to PostgreSQL without interrupting cashiers.

## 7. Timezone & Daily Collection Accounting (`Asia/Dhaka`, UTC+06:00)
- All timestamps are persisted in UTC (`TIMESTAMPTZ`).
- `DhakaClock.GetDhakaDayUtcRange(date)` converts a Bangladesh calendar date `YYYY-MM-DD` to `[YYYY-MM-DD 00:00:00+06:00, nextDay 00:00:00+06:00)` in UTC (e.g. `2026-12-07` -> `[2026-12-06T18:00:00Z, 2026-12-07T18:00:00Z)`), independent of host OS timezone.
- **Collection Semantics:**
  - Gross payments = all payments at `branchId` whose `received_at` falls in that Dhaka day (even if reversed on a later day—historical daily reports never mutate).
  - Reversals = all reversals whose `reversed_at` falls in that Dhaka day, attributed to `original_payment.receiving_branch_id`.
  - Net collection = `GrossPaymentsTotal - ReversalsTotal`.
- Future `receivedAt` timestamps (> UTC now + 5s clock skew tolerance) are rejected with `422`.

## 8. Assumptions & Production Improvements
- **Assumptions where spec was open:** Auto-assigned 3-digit branch codes (`001`–`999`) when not supplied; `Idempotency-Key` is optional for simple API clients and always sent by the React UI; no authentication/RBAC as specified.
- **Production Improvements:**
  - Add proper EF Core versioned migrations + CI migration job rather than startup DDL execution.
  - Add authentication, role-based access control (Admin vs Cashier), and an immutable audit log recording `actor_user_id`.
  - Add pagination (`limit`/`offset` or keyset) on `GET /students` and `GET /branches/{id}/collections` for large datasets.
  - Add periodic cleanup/TTL archival for `idempotency_records` (e.g., retain 30 days) and OpenTelemetry metrics/tracing.
